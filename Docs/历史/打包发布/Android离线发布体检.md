# Android 离线发布体检

检查日期：2026-10-21。对象：`Client/Build/Android/20261020_215056/FirepowerLoop-0.1.27.apk`，对比包 `Client/Build/Android/20261020_140034/FirepowerLoop-0.1.26.apk`。

## 本轮结论

0.1.27 通过 APK 签名完整性检查，证书在项目现有测试签名白名单内，可作为内部真机测试的候选包。该包是可调试构建，使用 Android Debug 证书，并携带局域网服务地址，因此不构成商店发布候选包的证据。

本轮只读取已有包、公开证书策略和源码，产出本文与检查结果；未操作 Unity 编辑器，未执行 Unity 测试、Player Build、APK 改写、重新签名、安装、网络探测或发布。真实安装、功能、性能和平台审核均不在本轮覆盖范围内。

## 实际包身份

| 项目 | 0.1.27 | 0.1.26 |
| --- | --- | --- |
| 包名 | com.firepowerloop.game | com.firepowerloop.game |
| versionName / versionCode | 0.1.27 / 17 | 0.1.26 / 16 |
| 大小 | 190,458,627 字节，约 181.64 MiB | 67,066,066 字节，约 63.96 MiB |
| minSdk / targetSdk | 22 / 35 | 22 / 35 |
| 原生架构 | arm64-v8a | arm64-v8a |
| debuggable | true | true |
| APK 签名验证 | 成功；v1、v2 为 true | 成功；v1、v2 为 true |
| 证书主体 | C=US, O=Android, CN=Android Debug | C=US, O=Android, CN=Android Debug |
| 符合现有证书白名单 | 是 | 否 |

SHA-256：

- 0.1.27：`4e34d688476cd9a88fb7280e44e234114026cc0173fa17e81e4ab9824e1d2733`
- 0.1.26：`bff27601f9d072dd35aaa55bd89d8598b20b78eb59f89d11ffaad2da7b6f5d17`

公开证书 SHA-256：

- 0.1.27：`ee30b78a81c36576770e53ebad16e927f662ef84080815aa511b7ee8e37bbfee`
- 0.1.26：`e541a940cc47b0f7af3f263d533f586843052102f883ea3debfe72e377811b17`

两者证书不同，不能作为同签名普通覆盖升级的验收样本。本机 0.1.26 的错误签名问题已记录在 [Android 签名说明](../../../Tools/Android/README.md)。本轮未改动证书白名单、密钥、历史 APK 或更新描述。

## 权限与包内配置

实际 Manifest 只声明两个权限：

- `android.permission.INTERNET`：资源更新及双人联机使用。
- `android.permission.REQUEST_INSTALL_PACKAGES`：项目整包更新安装能力引入。

以上仅是 Manifest 权限清单，不代表游戏或 SDK 没有数据处理行为。

两个 APK 内的启动配置相同：

| 文件 | 实际内容 |
| --- | --- |
| assets/hostConfig.json | resourceServer = http://192.168.31.94:8001 |
| assets/networkConfig.json | gameGateEndpoint = 192.168.31.94:31011 |
| assets/diagnosticConfig.json | mode = LocalGameServer，reportUrl 为空，地址由代码根据局域网网关推导 |

APK 文件名清单中没有 `.keystore`、`.jks` 或 `android-signing.local.json`。这项检查只覆盖归档条目名称，未对二进制字符串、完整依赖和敏感内容做审计。

## 启动与隐私实现

本轮读到的实现事实：

- [Launcher](../../../Client/Assets/Boot/Launcher.cs) 在 Boot 期间调用诊断启动入口。
- [DiagnosticReportSender](../../../Client/Assets/Boot/Runtime/DiagnosticReportSender.cs) 的 Tick 在配置有效、有待传记录且满足退避条件时自动发送，不是只有点击上传才发送。
- LocalGameServer 模式从内网网关 IP 推导 `http://<IP>:31012/diagnostics/errors`，空 reportUrl 不关闭该模式。
- [DiagnosticReportStore](../../../Client/Assets/Boot/Runtime/DiagnosticReportStore.cs) 的统计字段包括来源、错误类别、位置指纹、版本、平台、日期、次数和 Boot 阶段等。
- [OnlineAccountSystem](../../../Client/Assets/Game/Scripts/System/Online/OnlineAccountSystem.cs) 已有账号注册、登录链路；[账号快照](../../../Client/Assets/Game/Scripts/Model/Online/OnlineAccountContracts.cs) 含用户名、账号 ID、玩家 ID 等状态。

即游戏存在诊断上报和账号服务两条数据处理链路，隐私材料不能按“只在本地保存分数”填写为不处理任何用户数据。

本轮对源码、插件 Manifest 和包清单的关键词检查没有找到 TapSDK、隐私同意或防沉迷接入记录。该结论范围为关键词检查，不含完整依赖审计。

## 包体变化

0.1.27 比 0.1.26 增加 123,392,561 字节，约 117.68 MiB。压缩条目增量排名前 12 项都位于 `assets/yoo/DefaultPackage/`，单项约 3.1—14.5 MiB。

本文只记录两份归档的条目差异，不据此推断重复资源、代码改动或打包模式。

## 检查方法

使用 Unity 安装附带的 Android SDK `build-tools/34.0.0/aapt.exe`、`apksigner.jar` 和 OpenJDK，分别对两个已有 APK 执行：

1. `aapt dump badging <APK>`
2. `aapt dump permissions <APK>`
3. `aapt dump xmltree <APK> AndroidManifest.xml`
4. `java -jar apksigner.jar verify --verbose --print-certs <APK>`

8 条命令退出码均为 0，表示元数据读取及两份 APK 的签名完整性验证成功，不表示设备或平台验收通过。额外对 0.1.27 运行项目现有 `validate_android_signature.ps1`，退出码为 0，证书符合测试策略。文件 SHA-256、条目大小和包内配置使用 Python 标准库读取，未提取或执行包内代码。

Android 官方发布准备说明要求准备、构建和测试 release 版本，并区分调试与发布设置：[Prepare your app for release](https://developer.android.com/studio/publish/preparing)。
