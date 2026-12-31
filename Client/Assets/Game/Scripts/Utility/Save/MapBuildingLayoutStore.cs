using System;
using System.IO;
using FirepowerLoop.MapData;
using Newtonsoft.Json;
using UnityEngine;

namespace Game
{
    /// <summary>按地图保存本机固定建筑布局，文件可交给地图编辑器导入。</summary>
    public sealed class MapBuildingLayoutStore
    {
        public const string FileExtension = ".json";
        private readonly string mapId;

        public string FilePath { get; }

        public MapBuildingLayoutStore(string mapId, string rootDirectory = null)
        {
            if (!MapBuildingLayout.IsValidMapId(mapId))
                throw new ArgumentException("地图 ID 无效。", nameof(mapId));

            this.mapId = mapId;
            FilePath = Path.Combine(rootDirectory ?? Application.persistentDataPath, "MapLayouts", mapId + FileExtension);
        }

        /// <summary>读取这张地图的本地布局。初次进入时允许文件不存在。</summary>
        public bool TryRead(out MapBuildingLayout layout, out string error)
        {
            if (File.Exists(FilePath))
                return TryReadFile(FilePath, out layout, out error);

            layout = null;
            error = null;
            return true;
        }

        /// <summary>读取开发人员选中的布局文件，地图版本与资源由调用方校验。</summary>
        public static bool TryReadFile(string path, out MapBuildingLayout layout, out string error)
        {
            try
            {
                layout = JsonConvert.DeserializeObject<MapBuildingLayout>(File.ReadAllText(path));
                if (layout == null || layout.Version < MapBuildingLayout.LegacyVersion ||
                    layout.Version > MapBuildingLayout.CurrentVersion)
                    throw new InvalidDataException("固定建筑布局格式或版本不受支持。");

                // 旧布局记录的是静态物件，保持存量摆放的行为。
                if (layout.Version < MapBuildingLayout.CurrentVersion && layout.Buildings != null)
                    foreach (var building in layout.Buildings)
                    {
                        if (building == null) continue;
                        if (layout.Version == MapBuildingLayout.LegacyVersion) building.IsDestructible = false;
                        building.BlocksMovement = true;
                        building.InitialDurability = 0;
                    }
                layout.Version = MapBuildingLayout.CurrentVersion;
                error = null;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException ||
                                               exception is UnauthorizedAccessException ||
                                               exception is JsonException)
            {
                layout = null;
                error = exception.Message;
                return false;
            }
        }

        /// <summary>先写同目录临时文件，成功后一次替换，失败时保留原布局。</summary>
        public bool TrySave(MapBuildingLayout layout, string sourceRevision, Rect bounds, out string error)
        {
            if (layout == null)
            {
                error = "没有可保存的固定建筑布局。";
                return false;
            }
            if (!layout.TryValidate(mapId, sourceRevision, bounds, out error))
                return false;

            string temporaryPath = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(temporaryPath, JsonConvert.SerializeObject(layout, Formatting.Indented));
                if (File.Exists(FilePath))
                    File.Replace(temporaryPath, FilePath, null);
                else
                    File.Move(temporaryPath, FilePath);

                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                               exception is JsonException)
            {
                error = exception.Message;
                return false;
            }
            finally
            {
                try { File.Delete(temporaryPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
