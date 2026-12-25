# 便携版只放在当前 Windows 用户的 FirepowerLoop 私有目录中。
$script:localMongoVersion = '8.0.40'
$script:localMongoArchiveSha256 = '24f564e8287ffde78bf7504452ca077f81e3f9f80412fac52b278691da9b2720'
$script:localMongoPort = 27117

function Get-LocalMongoLayout {
    $appData = $env:LOCALAPPDATA
    if ([string]::IsNullOrWhiteSpace($appData)) {
        throw '找不到当前 Windows 用户的本地应用数据目录。请修复用户配置，或设置自己的 MongoDB 连接地址。'
    }
    $root = [IO.Path]::GetFullPath((Join-Path $appData 'FirepowerLoop\OnlineLocal\MongoDB'))
    $packageName = "mongodb-windows-x86_64-$script:localMongoVersion"
    $install = Join-Path $root $packageName
    return @{
        Root = $root
        PackageName = $packageName
        Install = $install
        Executable = Join-Path $install 'bin\mongod.exe'
        Data = Join-Path $root 'data'
        Log = Join-Path $root 'mongod.log'
    }
}

function Install-LocalMongoDB {
    param([hashtable]$Layout)

    $architecture = $env:PROCESSOR_ARCHITECTURE
    if ($env:PROCESSOR_ARCHITEW6432) {
        $architecture = $env:PROCESSOR_ARCHITEW6432
    }
    if ($architecture -ne 'AMD64') {
        throw '一键配置需要 x64 Windows。请在支持的电脑上运行，或设置自己的 MongoDB 连接地址。'
    }

    $staging = [IO.Path]::GetFullPath((Join-Path $Layout.Root ('setup-' + [Guid]::NewGuid().ToString('N'))))
    if (-not $staging.StartsWith($Layout.Root + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'MongoDB 临时下载位置不在项目的本机数据目录内。'
    }
    [void][IO.Directory]::CreateDirectory($staging)
    $archive = Join-Path $staging "$($Layout.PackageName).zip"
    $uri = "https://fastdl.mongodb.org/windows/$($Layout.PackageName).zip"
    $originalTls = [Net.ServicePointManager]::SecurityProtocol
    try {
        Write-Host "[本地联机服务器] 正在从 MongoDB 官网下载 $script:localMongoVersion（约 810 MB），请保持窗口打开。"
        [Net.ServicePointManager]::SecurityProtocol = $originalTls -bor [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $uri -OutFile $archive -TimeoutSec 300
        }
        catch {
            throw 'MongoDB 下载失败。请检查网络能否访问 fastdl.mongodb.org，再按 M 重试。'
        }
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $script:localMongoArchiveSha256) {
            throw 'MongoDB 下载文件校验失败。请按 M 重新下载。'
        }

        Write-Host '[本地联机服务器] 下载校验通过，正在解压 MongoDB。'
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $extracted = Join-Path $staging 'runtime'
        [void][IO.Directory]::CreateDirectory((Join-Path $extracted 'bin'))
        $zip = [IO.Compression.ZipFile]::OpenRead($archive)
        try {
            # 官方 ZIP 还含路由器和调试符号，本机单实例仅需 mongod 与随附许可证。
            $archiveRoot = "mongodb-win32-x86_64-windows-$script:localMongoVersion"
            foreach ($file in @('bin/mongod.exe', 'LICENSE-Community.txt', 'MPL-2', 'THIRD-PARTY-NOTICES')) {
                $entry = $zip.GetEntry("$archiveRoot/$file")
                if ($null -eq $entry) { throw "MongoDB 压缩包缺少 $file。请检查下载版本。" }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $extracted $file))
            }
        }
        finally {
            $zip.Dispose()
        }
        if (Test-Path -LiteralPath $Layout.Install) {
            throw "MongoDB 程序目录不完整：$($Layout.Install)。请将这个程序目录改名后按 M 重试。账号数据在单独的 data 目录。"
        }
        # 完整解压后再移入正式目录，下次启动只复用完整安装。
        [IO.Directory]::Move($extracted, $Layout.Install)
    }
    finally {
        [Net.ServicePointManager]::SecurityProtocol = $originalTls
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Stop-LocalMongoDB {
    param([Diagnostics.Process]$Process)

    if ($null -eq $Process) { return }
    try {
        if (-not $Process.HasExited) {
            $Process.Kill()
            if (-not $Process.WaitForExit(5000)) {
                Write-Host '[本地联机服务器] 本窗口启动的 MongoDB 仍在退出，请稍后再启动服务器。'
            }
        }
    }
    catch {
        Write-Host "[本地联机服务器] 无法停止本窗口启动的 MongoDB：$($_.Exception.GetType().Name)"
    }
    finally {
        $Process.Dispose()
    }
}

function Prepare-LocalMongoDB {
    param([hashtable]$Layout, [switch]$AllowDownload)

    [void][IO.Directory]::CreateDirectory($Layout.Root)
    try {
        $lock = [IO.File]::Open((Join-Path $Layout.Root 'setup.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
    }
    catch [IO.IOException] {
        throw '无法锁定 FirepowerLoop 的 MongoDB 配置目录。若另一个启动窗口正在配置，请等它结束再重试。'
    }

    $process = $null
    try {
        if (-not (Test-TcpPortFree $script:localMongoPort)) {
            throw "MongoDB 所需的本机端口 $script:localMongoPort 已被占用。请关闭占用端口的窗口，再按 R 或 M 重试。"
        }
        if (-not (Test-Path -LiteralPath $Layout.Executable -PathType Leaf)) {
            if (-not $AllowDownload) { throw '找不到本地 MongoDB 程序，请按 M 配置。' }
            Install-LocalMongoDB $Layout
        }

        [void][IO.Directory]::CreateDirectory($Layout.Data)
        Write-Host "[本地联机服务器] 正在启动本机 MongoDB，账号数据目录为 $($Layout.Data)"
        $startInfo = [Diagnostics.ProcessStartInfo]::new()
        $startInfo.FileName = $Layout.Executable
        $startInfo.Arguments = "--bind_ip 127.0.0.1 --port $script:localMongoPort --dbpath `"$($Layout.Data)`" --logpath `"$($Layout.Log)`" --logappend"
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $false
        $process = [Diagnostics.Process]::Start($startInfo)
        if ($null -eq $process) { throw '未能创建 MongoDB 进程。' }

        # 必须是本窗口刚启动的 MongoDB 在监听，不能误接入占用端口的其他程序。
        $timer = [Diagnostics.Stopwatch]::StartNew()
        while ($timer.Elapsed.TotalSeconds -lt 25 -and -not $process.HasExited) {
            if (Get-NetTCPConnection -State Listen -LocalAddress '127.0.0.1' -LocalPort $script:localMongoPort -OwningProcess $process.Id -ErrorAction SilentlyContinue) {
                Write-Host '[本地联机服务器] 本机 MongoDB 已就绪，正在继续启动联机服务器。'
                $readyProcess = $process
                $process = $null
                return $readyProcess
            }
            Start-Sleep -Milliseconds 250
        }
        if ($process.HasExited -and $process.ExitCode -eq -1073741515) {
            throw 'MongoDB 缺少运行库。请安装 Microsoft Visual C++ Redistributable x64，再按 R 重试。'
        }
        throw "MongoDB 没有启动成功。请查看 $($Layout.Log)，处理后按 R 或 M 重试。"
    }
    finally {
        Stop-LocalMongoDB $process
        $lock.Dispose()
    }
}
