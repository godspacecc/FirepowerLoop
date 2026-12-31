using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FirepowerLoop.MapData;
using UnityEditor;
using UnityEngine;
using MapBuildingLayoutStore = Game.MapBuildingLayoutStore;

namespace FirepowerLoop.MapAuthoring
{
    /// <summary>在二维画布中绘制、放置和保存新地图。</summary>
    internal sealed class MapEditorWindow : EditorWindow
    {
        private enum Layer { Safety, Buildings, Enemies, Guards, Terrain }
        private static readonly Color SafeColor = new Color(.29f, .75f, .44f, .43f);
        private static readonly Color BuildingColor = new Color(.76f, .75f, .61f);
        private static readonly Color FacilityColor = new Color(.89f, .66f, .34f);
        private static readonly Color EnemyColor = new Color(.89f, .59f, .40f);
        private static readonly Color GuardColor = new Color(.29f, .76f, .91f);
        private static readonly Color RiverColor = new Color(.28f, .56f, .72f);
        private readonly bool[] _visible = { true, true, true, true, true };
        private readonly List<MapEditorData> _undo = new List<MapEditorData>();
        private readonly List<MapEditorData> _redo = new List<MapEditorData>();
        private MapEditorData _map;
        private Layer _layer;
        private string _newId = "map_example";
        private int _newWidth = 160;
        private int _newHeight = 112;
        private int _width = 160;
        private int _height = 112;
        private int _radius = 8;
        private int _selected = -1;
        private bool _facilityMode;
        private byte _placementQuarterTurns;
        private Vector2 _pan;
        private float _zoom = 1f;
        private bool _creating;
        private bool _settings;
        private bool _erase;
        private bool _panTool;
        private bool _space;
        private bool _panning;
        private bool _stroke;
        private bool _drag;
        private bool _dragRecorded;
        private Vector2 _previous;
        private GameObject _prefab;
        private Rect _canvas;
        private string _error;
        private bool _canMergeBuildingLayout;
        private DateTime? _buildingLayoutWriteTime;
        private long _buildingLayoutLength;
        private bool _referencePanel;
        private ReferenceImageSettings _referenceImage;
        private Texture2D _referenceTexture;
        private string _referenceError;

        /// <summary>按地图保存在本机的底图设置，尺寸和偏移使用地图米制坐标。</summary>
        [Serializable]
        private sealed class ReferenceImageSettings
        {
            public string Path;
            public bool Visible = true;
            public float Opacity = .5f;
            public float FitWidth;
            public float ScalePercent = 100f;
            public Vector2 Offset;
        }

        private sealed class CellPreview
        {
            internal Texture2D Texture;
            internal Color32[] Pixels;
            internal bool Dirty = true;
            internal RectInt? HighlightGrid;
        }

        private readonly CellPreview _safetyPreview = new CellPreview();
        private readonly CellPreview _riverPreview = new CellPreview();
        private bool UsesGridBrush => _layer == Layer.Safety || _layer == Layer.Terrain;

        /// <summary>供驻守点属性选择的敌池标识及显示名。</summary>
        private string[] _guardEnemyIds;
        private string[] _guardEnemyLabels;
        private string _guardPlacementEnemyId = "enemy.arcade.zombie.shambler";
        private string _guardEnemyLoadError;

        [MenuItem("Tools/场景/地图编辑器", false, 311)]
        public static void OpenWindow()
        {
            var window = GetWindow<MapEditorWindow>("地图编辑器");
            window.minSize = new Vector2(850, 480);
            window.saveChangesMessage = "保存对当前地图的修改？";
        }

        public override void SaveChanges()
        {
            if (!TrySave())
                return;
            base.SaveChanges();
        }

        private void OnDisable()
        {
            if (_safetyPreview.Texture != null) DestroyImmediate(_safetyPreview.Texture);
            if (_riverPreview.Texture != null) DestroyImmediate(_riverPreview.Texture);
            ReleaseReferenceTexture();
        }

        private void OnProjectChange()
        {
            _guardEnemyIds = null;
            _buildingLayoutWriteTime = null;
        }

        private void OnInspectorUpdate()
        {
            if (_map == null || hasUnsavedChanges) return;

            RefreshBuildingMerge();
        }

        private void OnGUI()
        {
            DrawToolbar();
            if (_creating)
                DrawNewMap();
            if (!string.IsNullOrEmpty(_error))
                EditorGUILayout.HelpBox(_error, MessageType.Warning);
            if (_map == null)
            {
                EditorGUILayout.HelpBox("新建地图，或打开本工具保存过的地图。", MessageType.Info);
                return;
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                DrawLayers();
                _canvas = GUILayoutUtility.GetRect(120, 4000, 200, 4000,
                    GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                DrawCanvas();
                DrawProperties();
            }
            EditorGUILayout.LabelField($"{_map.Id} · {_map.Width} × {_map.Height} 米", EditorStyles.miniLabel);
            HandleInput(Event.current);
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("新建地图", EditorStyles.toolbarButton))
                    _creating = !_creating;
                if (GUILayout.Button("打开地图", EditorStyles.toolbarDropDown))
                    ShowMaps();
                if (_map == null)
                    return;
                if (GUILayout.Button($"地图设置 · {_map.Width} × {_map.Height} 米", EditorStyles.toolbarButton))
                {
                    _settings = !_settings;
                    _referencePanel = false;
                    SyncSize();
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_undo.Count == 0))
                    if (GUILayout.Button("撤销", EditorStyles.toolbarButton))
                        Restore(_undo, _redo);
                using (new EditorGUI.DisabledScope(_redo.Count == 0))
                    if (GUILayout.Button("重做", EditorStyles.toolbarButton))
                        Restore(_redo, _undo);
                if (_canMergeBuildingLayout)
                {
                    string tip = hasUnsavedChanges ? "请先保存地图中的其他修改。" : "合并本机制作布局并重新生成场景。";
                    using (new EditorGUI.DisabledScope(hasUnsavedChanges || EditorApplication.isPlayingOrWillChangePlaymode))
                        if (GUILayout.Button(new GUIContent("合并物件到场景", tip), EditorStyles.toolbarButton))
                            MergeBuildingLayout();
                }
                if (GUILayout.Button("保存地图", EditorStyles.toolbarButton))
                    TrySave();
            }
            if (_map == null)
                return;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                string primaryTool = UsesGridBrush ? "画笔" : "放置 / 移动";
                if (GUILayout.Toggle(!_panTool && !_erase, primaryTool, EditorStyles.toolbarButton))
                    _panTool = _erase = false;
                if (GUILayout.Toggle(_erase, "橡皮擦", EditorStyles.toolbarButton))
                {
                    _erase = true;
                    _panTool = false;
                }
                if (GUILayout.Toggle(_panTool, "拖动画布", EditorStyles.toolbarButton))
                {
                    _panTool = true;
                    _erase = false;
                }
                if (GUILayout.Button("参考图 ▾", EditorStyles.toolbarButton))
                {
                    _referencePanel = !_referencePanel;
                    _settings = false;
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("−", EditorStyles.toolbarButton))
                    _zoom = Mathf.Max(.25f, _zoom / 1.2f);
                GUILayout.Label($"{Mathf.RoundToInt(_zoom * 100)}%");
                if (GUILayout.Button("＋", EditorStyles.toolbarButton))
                    _zoom = Mathf.Min(32, _zoom * 1.2f);
            }
        }

        private void DrawNewMap()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _newId = EditorGUILayout.TextField("地图 ID", _newId);
                int width = EditorGUILayout.IntField("宽度（米）", _newWidth);
                int height = EditorGUILayout.IntField("高度（米）", _newHeight);
                _newWidth = width;
                _newHeight = height;
                if (!GUILayout.Button("创建") || !CanReplace())
                    return;
                if (!MapEditorData.IsValidId(_newId) || !ValidSize(width, height))
                {
                    _error = "地图 ID 使用小写字母、数字、短横线或下划线。宽高各为 1 至 1024 米。";
                    return;
                }
                var map = new MapEditorData { Id = _newId, Width = width, Height = height };
                if (File.Exists(map.SourcePath) || File.Exists(map.ScenePath) || File.Exists(map.PlayPath))
                {
                    _error = "该地图 ID 已存在。";
                    return;
                }
                OpenMap(map, true);
            }
        }

        private void ShowMaps()
        {
            var menu = new GenericMenu();
            string[] paths = Directory.Exists(MapEditorData.SourceDirectory)
                ? Directory.GetFiles(MapEditorData.SourceDirectory, "*.bytes")
                : Array.Empty<string>();
            if (paths.Length == 0)
                menu.AddDisabledItem(new GUIContent("没有已保存地图"));
            foreach (string path in paths.OrderBy(item => item, StringComparer.Ordinal))
                menu.AddItem(new GUIContent(Path.GetFileNameWithoutExtension(path)), false, () =>
                {
                    if (!CanReplace())
                        return;
                    try { OpenMap(MapEditorData.Read(path), false); }
                    catch (Exception error) { _error = error.Message; }
                });
            menu.ShowAsContext();
        }

        private void OpenMap(MapEditorData map, bool dirty)
        {
            _map = map;
            _safetyPreview.Dirty = _riverPreview.Dirty = true;
            _creating = _settings = false;
            _error = null;
            hasUnsavedChanges = dirty;
            _canMergeBuildingLayout = false;
            _buildingLayoutWriteTime = null;
            _undo.Clear();
            _redo.Clear();
            _selected = -1;
            _pan = Vector2.zero;
            _zoom = 1f;
            SyncSize();
            RestoreReferenceImage();
            if (!dirty) RefreshBuildingMerge();
            Repaint();
        }

        private bool CanReplace() => !hasUnsavedChanges ||
            EditorUtility.DisplayDialog("尚有修改", "放弃当前地图未保存的修改？", "放弃", "取消");

        private bool TrySave()
        {
            if (_map == null)
                return false;
            try
            {
                MapEditorExport.Save(_map);
                _error = null;
                hasUnsavedChanges = false;
                _buildingLayoutWriteTime = null;
                RefreshBuildingMerge();
                return true;
            }
            catch (Exception error)
            {
                _error = error.Message;
                return false;
            }
        }

        /// <summary>检测当前地图的本机布局，仅在有效摆放有变化时显示合并入口。</summary>
        private void RefreshBuildingMerge()
        {
            var store = new MapBuildingLayoutStore(_map.Id);
            var file = new FileInfo(store.FilePath);
            DateTime? writeTime = file.Exists ? file.LastWriteTimeUtc : (DateTime?)null;
            long length = file.Exists ? file.Length : 0;
            if (writeTime == _buildingLayoutWriteTime && length == _buildingLayoutLength && writeTime.HasValue)
                return;

            _buildingLayoutWriteTime = writeTime;
            _buildingLayoutLength = length;
            bool canMerge = writeTime.HasValue && ReadBuildingMerge(store, out _, out _);
            if (canMerge == _canMergeBuildingLayout) return;
            _canMergeBuildingLayout = canMerge;
            Repaint();
        }

        /// <summary>复用地图版本、坐标和预制体校验，在副本上比较布局差异。</summary>
        private bool ReadBuildingMerge(MapBuildingLayoutStore store, out MapEditorData merged, out string error)
        {
            merged = null;
            if (!store.TryRead(out var layout, out error) || layout == null)
                return false;

            MapEditorData candidate = CopyMap(_map);
            if (!candidate.TryImportBuildingLayout(layout, out error) || candidate.Buildings.SequenceEqual(_map.Buildings))
                return false;

            merged = candidate;
            return true;
        }

        /// <summary>重新校验并保存地图，成功后备份本次布局，避免下次开局重新应用。</summary>
        private void MergeBuildingLayout()
        {
            if (hasUnsavedChanges || EditorApplication.isPlayingOrWillChangePlaymode) return;

            var store = new MapBuildingLayoutStore(_map.Id);
            var file = new FileInfo(store.FilePath);
            if (!file.Exists || !ReadBuildingMerge(store, out var merged, out _error))
            {
                _buildingLayoutWriteTime = null;
                RefreshBuildingMerge();
                return;
            }

            try
            {
                MapEditorExport.Save(merged);
            }
            catch (Exception error)
            {
                _error = error.Message;
                return;
            }

            Checkpoint();
            _map = merged;
            hasUnsavedChanges = false;
            _layer = Layer.Buildings;
            _visible[(int)_layer] = true;
            _facilityMode = false;
            _selected = -1;
            try
            {
                var latest = new FileInfo(store.FilePath);
                if (latest.Exists && latest.LastWriteTimeUtc == file.LastWriteTimeUtc && latest.Length == file.Length)
                    File.Move(store.FilePath, $"{store.FilePath}.{Guid.NewGuid():N}.merged");
                else if (latest.Exists)
                    _error = "地图已保存。布局文件在合并时发生变化，已保留该文件。";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                _error = $"地图已保存，但布局备份失败：{error.Message}";
            }

            _buildingLayoutWriteTime = null;
            RefreshBuildingMerge();
        }

        private void DrawLayers()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(190), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Label("图层", EditorStyles.boldLabel);
                LayerRow(Layer.Enemies, "波次刷怪点", EnemyColor);
                LayerRow(Layer.Guards, "驻守刷怪点", GuardColor);
                LayerRow(Layer.Buildings, "建筑", BuildingColor);
                LayerRow(Layer.Safety, "安全区", SafeColor);
                LayerRow(Layer.Terrain, "地形", RiverColor);
            }
        }

        private void LayerRow(Layer layer, string title, Color color)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var swatch = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(false));
                EditorGUI.DrawRect(swatch, color);
                if (GUILayout.Toggle(_layer == layer, title, EditorStyles.miniButton) && _layer != layer)
                {
                    _layer = layer;
                    _selected = -1;
                    _erase = _panTool = false;
                }
                _visible[(int)layer] = GUILayout.Toggle(_visible[(int)layer], "可见", GUILayout.Width(49));
            }
        }

        private void DrawProperties()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(200), GUILayout.ExpandHeight(true)))
            {
                if (_referencePanel)
                {
                    DrawReferenceProperties();
                    return;
                }
                if (_settings)
                {
                    GUILayout.Label("地图设置", EditorStyles.boldLabel);
                    _width = EditorGUILayout.IntField("宽度（米）", _width);
                    _height = EditorGUILayout.IntField("高度（米）", _height);
                    Rect bounds = MapEditorData.GetBounds(_width, _height);
                    RectInt grid = MapEditorData.GetGridBounds(bounds);
                    int outside = _map.SafeCells.Count(cell => !grid.Contains(cell)) +
                        _map.RiverCells.Count(cell => !grid.Contains(cell)) +
                        _map.EnemyPoints.Count(point => !bounds.Contains(point)) +
                        _map.GuardPoints.Count(point => !bounds.Contains(point.Position)) +
                        _map.Buildings.Count(building => !bounds.Contains(building.Position)) +
                        _map.Facilities.Count(facility => !MapEditorData.ContainsFacility(bounds, facility));
                    if (outside > 0)
                        EditorGUILayout.HelpBox($"有 {outside} 个单元或对象超出新边界，请先擦除或移回范围。", MessageType.Warning);
                    using (new EditorGUI.DisabledScope(outside > 0 || !ValidSize(_width, _height) ||
                        _width == _map.Width && _height == _map.Height))
                    {
                        if (GUILayout.Button("应用尺寸"))
                        {
                            Checkpoint();
                            _map.Width = _width;
                            _map.Height = _height;
                        }
                    }
                    return;
                }
                if (_erase || UsesGridBrush)
                {
                    GUILayout.Label(_erase ? "橡皮擦设置" : "画笔设置", EditorStyles.boldLabel);
                    if (_layer == Layer.Terrain) EditorGUILayout.LabelField("地形类型", "河流");
                    _radius = EditorGUILayout.IntSlider("半径（格）", _radius, 1, 32);
                    return;
                }
                if (_layer == Layer.Buildings)
                {
                    GUILayout.Label("建筑", EditorStyles.boldLabel);
                    bool facilityMode = GUILayout.Toolbar(_facilityMode ? 1 : 0, new[] { "固定建筑", "功能建筑" }) == 1;
                    if (_facilityMode != facilityMode)
                    {
                        _facilityMode = facilityMode;
                        _selected = -1;
                        _error = null;
                    }
                    if (_facilityMode)
                        DrawFacilityProperties();
                    else DrawStaticBuildingProperties();
                }
                else if (_layer == Layer.Guards)
                    DrawGuardProperties();
                else
                    GUILayout.Label("波次刷怪点", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(_selected < 0))
                    if (GUILayout.Button("删除选中项"))
                        RemoveSelected();
            }
        }

        /// <summary>参考图的修改独立于地图保存和撤销，只记录在当前机器。</summary>
        private string ReferencePreferencesKey =>
            $"FirepowerLoop.MapEditor.ReferenceImage.{Application.dataPath}.{_map.Id}";

        private void DrawReferenceProperties()
        {
            GUILayout.Label("参考图", EditorStyles.boldLabel);
            if (_referenceImage != null)
                EditorGUILayout.LabelField(new GUIContent(Path.GetFileName(_referenceImage.Path), _referenceImage.Path));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(_referenceImage == null ? "选择图片" : "更换图片"))
                {
                    string path = EditorUtility.OpenFilePanelWithFilters("选择参考图", "",
                        new[] { "PNG 或 JPEG", "png,jpg,jpeg" });
                    if (!string.IsNullOrEmpty(path))
                        SetReferenceImage(path);
                }
                using (new EditorGUI.DisabledScope(_referenceImage == null))
                    if (GUILayout.Button("移除"))
                    {
                        ReleaseReferenceTexture();
                        _referenceImage = null;
                        _referenceError = null;
                        EditorPrefs.DeleteKey(ReferencePreferencesKey);
                    }
            }

            if (!string.IsNullOrEmpty(_referenceError))
                EditorGUILayout.HelpBox(_referenceError, MessageType.Warning);
            if (_referenceTexture == null)
                return;

            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 76;
            try
            {
                using (var change = new EditorGUI.ChangeCheckScope())
                {
                    _referenceImage.Visible = EditorGUILayout.ToggleLeft("显示参考图", _referenceImage.Visible);
                    _referenceImage.Opacity = EditorGUILayout.Slider("透明度", _referenceImage.Opacity * 100, 0, 100) / 100;
                    _referenceImage.ScalePercent = Mathf.Clamp(
                        EditorGUILayout.FloatField("缩放（%）", _referenceImage.ScalePercent), 1, 10000);
                    var offset = _referenceImage.Offset;
                    offset.x = Mathf.Clamp(EditorGUILayout.FloatField("偏移 X（米）", offset.x), -100000, 100000);
                    offset.y = Mathf.Clamp(EditorGUILayout.FloatField("偏移 Y（米）", offset.y), -100000, 100000);
                    _referenceImage.Offset = offset;
                    if (change.changed)
                        SaveReferenceImage();
                }
                if (GUILayout.Button("适合地图范围"))
                {
                    FitReferenceImage();
                    SaveReferenceImage();
                }
            }
            finally { EditorGUIUtility.labelWidth = labelWidth; }
        }

        private void RestoreReferenceImage()
        {
            ReleaseReferenceTexture();
            _referenceImage = null;
            _referenceError = null;
            string saved = EditorPrefs.GetString(ReferencePreferencesKey);
            if (string.IsNullOrEmpty(saved))
                return;

            _referenceImage = JsonUtility.FromJson<ReferenceImageSettings>(saved);
            if (_referenceImage != null)
                TryReadReferenceTexture(_referenceImage.Path);
        }

        private void SetReferenceImage(string path)
        {
            if (!TryReadReferenceTexture(path))
                return;
            if (_referenceImage == null || _referenceImage.Path != path)
            {
                _referenceImage = new ReferenceImageSettings { Path = path };
                FitReferenceImage();
            }
            SaveReferenceImage();
        }

        /// <summary>按原比例读取本地图片，成功后才释放旧底图。</summary>
        private bool TryReadReferenceTexture(string path)
        {
            Texture2D texture = null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!ImageConversion.LoadImage(texture, bytes, markNonReadable: true))
                    throw new InvalidDataException("请选择有效的 PNG 或 JPEG 图片。");
                ReleaseReferenceTexture();
                _referenceTexture = texture;
                _referenceError = null;
                return true;
            }
            catch (Exception error)
            {
                if (texture != null) DestroyImmediate(texture);
                _referenceError = $"无法打开参考图。{error.Message}";
                return false;
            }
        }

        private void ReleaseReferenceTexture()
        {
            if (_referenceTexture != null) DestroyImmediate(_referenceTexture);
            _referenceTexture = null;
        }

        private void SaveReferenceImage() =>
            EditorPrefs.SetString(ReferencePreferencesKey, JsonUtility.ToJson(_referenceImage));

        private void FitReferenceImage()
        {
            float aspect = (float)_referenceTexture.width / _referenceTexture.height;
            _referenceImage.FitWidth = Mathf.Min(_map.Width, _map.Height * aspect);
            _referenceImage.ScalePercent = 100f;
            _referenceImage.Offset = Vector2.zero;
        }

        private Rect ReferenceWorldRect()
        {
            float width = _referenceImage.FitWidth * _referenceImage.ScalePercent / 100;
            Vector2 size = new Vector2(width, width * _referenceTexture.height / _referenceTexture.width);
            return new Rect(_referenceImage.Offset - size / 2, size);
        }

        /// <summary>以地图坐标绘制底图并裁在地图边界内，网格和标记随后叠加。</summary>
        private void DrawReferenceImage(Rect mapRect)
        {
            if (_referenceTexture == null || !_referenceImage.Visible || _referenceImage.Opacity <= 0)
                return;
            Rect imageRect = ToGuiRect(ReferenceWorldRect());
            imageRect.position -= mapRect.position;
            GUI.BeginClip(mapRect);
            Color color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * _referenceImage.Opacity);
            GUI.DrawTexture(imageRect, _referenceTexture);
            GUI.color = color;
            GUI.EndClip();
        }

        /// <summary>选择放置时使用的敌人，或修改已选驻守点的敌人类型。</summary>
        private void DrawGuardProperties()
        {
            GUILayout.Label("驻守刷怪点", EditorStyles.boldLabel);
            if (_guardEnemyIds == null)
                LoadGuardEnemies();
            if (_guardEnemyIds.Length == 0)
            {
                EditorGUILayout.HelpBox(_guardEnemyLoadError ?? "幸存者敌池为空。", MessageType.Warning);
                return;
            }

            bool hasSelection = _selected >= 0 && _selected < _map.GuardPoints.Count;
            string enemyId = hasSelection ? _map.GuardPoints[_selected].EnemyId : _guardPlacementEnemyId;
            int current = Array.IndexOf(_guardEnemyIds, enemyId);
            int chosen;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("敌人类型", GUILayout.Width(57));
                chosen = EditorGUILayout.Popup(current, _guardEnemyLabels);
            }
            if (current < 0)
                EditorGUILayout.HelpBox($"找不到敌人类型：{enemyId}", MessageType.Warning);
            if (chosen < 0 || chosen == current)
                return;

            _guardPlacementEnemyId = _guardEnemyIds[chosen];
            if (hasSelection)
            {
                Checkpoint();
                var point = _map.GuardPoints[_selected];
                _map.GuardPoints[_selected] = new MapGuardSpawnPoint(point.Position, _guardPlacementEnemyId);
            }
            _error = null;
        }

        /// <summary>直接读取编辑器中的既有 Luban 敌池资源，无需启动游戏架构。</summary>
        private void LoadGuardEnemies()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Config/tbsurvivorenemy.bytes");
            try
            {
                if (asset == null)
                    throw new InvalidDataException("找不到 tbsurvivorenemy.bytes。");
                var entries = new global::TbSurvivorEnemy(new Luban.ByteBuf(asset.bytes)).DataList;
                _guardEnemyIds = entries.Select(entry => entry.EnemyId).ToArray();
                _guardEnemyLabels = entries.Select(entry => entry.Id == "shambler" ? "普通游荡者" : entry.Id).ToArray();
                _guardEnemyLoadError = null;
            }
            catch (Exception error)
            {
                _guardEnemyIds = Array.Empty<string>();
                _guardEnemyLabels = Array.Empty<string>();
                _guardEnemyLoadError = "无法读取幸存者敌池。" + error.Message;
            }
        }

        private void DrawStaticBuildingProperties()
        {
            _prefab = (GameObject)EditorGUILayout.ObjectField("放置预制体", _prefab, typeof(GameObject), false);
            if (_prefab != null && !MapEditorExport.IsBuildingPrefab(_prefab))
                EditorGUILayout.HelpBox("请选择 Game/Prefabs 下的正式预制体。", MessageType.Warning);
            if (_selected < 0 || _selected >= _map.Buildings.Count)
                return;

            MapEditorData.Building item = _map.Buildings[_selected];
            GUILayout.Label("选中：" + Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(item.Guid)));
            float rotation = EditorGUILayout.DelayedFloatField("旋转角度", item.Rotation);
            if (!Mathf.Approximately(rotation, item.Rotation) && !float.IsNaN(rotation) && !float.IsInfinity(rotation))
            {
                Checkpoint();
                item.Rotation = rotation;
                _map.Buildings[_selected] = item;
            }
        }

        private void DrawFacilityProperties()
        {
            EditorGUILayout.LabelField("设施", "路障");
            byte angle = _selected >= 0 ? _map.Facilities[_selected].QuarterTurns : _placementQuarterTurns;
            int turn = 0;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("−90°")) turn = -1;
                GUILayout.Label($"{angle * 90}°");
                if (GUILayout.Button("＋90°")) turn = 1;
            }
            GUILayout.Label("对局开始时已建成，可被摧毁。", EditorStyles.wordWrappedMiniLabel);
            if (turn == 0) return;
            byte rotated = (byte)((angle + turn + 4) % 4);
            if (_selected < 0) _placementQuarterTurns = rotated;
            else UpdateFacility(_map.Facilities[_selected].Position, rotated, recordUndo: true);
        }

        private void DrawCanvas()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            GUI.BeginClip(_canvas);
            Rect area = new Rect(Vector2.zero, _canvas.size);
            EditorGUI.DrawRect(area, new Color(.11f, .13f, .14f));
            Rect mapRect = ToGuiRect(_map.Bounds);
            EditorGUI.DrawRect(mapRect, new Color(.19f, .23f, .20f));
            DrawReferenceImage(mapRect);
            float scale = Scale;
            int stride = scale < 7 ? 10 : 1;
            Rect bounds = _map.Bounds;
            var grid = new Color(1f, 1f, 1f, .09f);
            for (float x = Mathf.Ceil(bounds.xMin); x < bounds.xMax; x += stride)
                EditorGUI.DrawRect(new Rect(ToGui(new Vector2(x, 0)).x, mapRect.y, 1, mapRect.height), grid);
            for (float y = Mathf.Ceil(bounds.yMin); y < bounds.yMax; y += stride)
                EditorGUI.DrawRect(new Rect(mapRect.x, ToGui(new Vector2(0, y)).y, mapRect.width, 1), grid);

            Rect pending = MapEditorData.GetBounds(_width, _height);
            bool previewSize = _settings && ValidSize(_width, _height) &&
                (_width != _map.Width || _height != _map.Height);
            var outside = new Color(.90f, .28f, .23f, .80f);
            RectInt? highlightedGrid = previewSize ? MapEditorData.GetGridBounds(pending) : (RectInt?)null;
            if (_visible[(int)Layer.Terrain] && _map.RiverCells.Count > 0)
                DrawCells(_riverPreview, _map.RiverCells, RiverColor, mapRect, highlightedGrid, outside);
            if (_visible[(int)Layer.Safety])
                DrawCells(_safetyPreview, _map.SafeCells, SafeColor, mapRect, highlightedGrid, outside);
            if (_visible[(int)Layer.Buildings])
            {
                for (int i = 0; i < _map.Buildings.Count; i++)
                {
                    MapEditorData.Building item = _map.Buildings[i];
                    DrawMarker(item.Position, new Vector2(22, 15), item.Rotation,
                        previewSize && !pending.Contains(item.Position) ? outside : BuildingColor,
                        _layer == Layer.Buildings && !_facilityMode && _selected == i);
                }
                for (int i = 0; i < _map.Facilities.Count; i++)
                {
                    MapFacilityPlacement facility = _map.Facilities[i];
                    DrawMarker(facility.Position, new Vector2(Mathf.Max(20, 1.6f * scale), Mathf.Max(8, .65f * scale)),
                        facility.QuarterTurns * 90,
                        previewSize && !MapEditorData.ContainsFacility(pending, facility) ? outside : FacilityColor,
                        _layer == Layer.Buildings && _facilityMode && _selected == i);
                }
            }
            if (_visible[(int)Layer.Enemies])
                for (int i = 0; i < _map.EnemyPoints.Count; i++)
                {
                    Vector2 point = _map.EnemyPoints[i];
                    DrawMarker(point, new Vector2(10, 10), 45,
                        previewSize && !pending.Contains(point) ? outside : EnemyColor,
                        _layer == Layer.Enemies && _selected == i);
                }

            Handles.BeginGUI();
            if (_visible[(int)Layer.Guards])
            {
                for (int i = 0; i < _map.GuardPoints.Count; i++)
                {
                    Vector2 point = _map.GuardPoints[i].Position;
                    Vector2 center = ToGui(point);
                    Handles.color = previewSize && !pending.Contains(point) ? outside : GuardColor;
                    Handles.DrawSolidDisc(center, Vector3.forward, 5f);
                    if (_layer == Layer.Guards && _selected == i)
                    {
                        Handles.color = Color.white;
                        Handles.DrawWireDisc(center, Vector3.forward, 8f);
                    }
                }
            }
            if (previewSize)
            {
                Rect limit = ToGuiRect(pending);
                Handles.color = outside;
                Handles.DrawAAPolyLine(2, new Vector3(limit.xMin, limit.yMin), new Vector3(limit.xMax, limit.yMin),
                    new Vector3(limit.xMax, limit.yMax), new Vector3(limit.xMin, limit.yMax),
                    new Vector3(limit.xMin, limit.yMin));
            }
            Vector2 mouse = Event.current.mousePosition;
            if (area.Contains(mouse) && mapRect.Contains(mouse) && (_erase || UsesGridBrush) &&
                _visible[(int)_layer] && !_panTool && !_space)
            {
                Handles.color = Color.white;
                Handles.DrawWireDisc(mouse, Vector3.forward, _radius * scale);
            }
            Handles.EndGUI();
            GUI.EndClip();
        }

        /// <summary>用一张点采样纹理绘制网格图层，避免每次重绘逐格提交绘制命令。</summary>
        private void DrawCells(CellPreview preview, HashSet<Vector2Int> cells, Color color,
            Rect mapRect, RectInt? highlightGrid, Color outside)
        {
            RectInt grid = _map.Grid;
            if (preview.Texture == null || preview.Texture.width != grid.width || preview.Texture.height != grid.height)
            {
                if (preview.Texture != null)
                    DestroyImmediate(preview.Texture);
                preview.Texture = new Texture2D(grid.width, grid.height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                preview.Pixels = new Color32[grid.width * grid.height];
                preview.Dirty = true;
            }
            if (preview.Dirty || !preview.HighlightGrid.Equals(highlightGrid))
            {
                Array.Clear(preview.Pixels, 0, preview.Pixels.Length);
                foreach (Vector2Int cell in cells)
                {
                    int index = (cell.y - grid.yMin) * grid.width + cell.x - grid.xMin;
                    preview.Pixels[index] = highlightGrid.HasValue && !highlightGrid.Value.Contains(cell) ? outside : color;
                }
                preview.Texture.SetPixels32(preview.Pixels);
                preview.Texture.Apply(false);
                preview.Dirty = false;
                preview.HighlightGrid = highlightGrid;
            }
            Rect bounds = _map.Bounds;
            GUI.DrawTextureWithTexCoords(mapRect, preview.Texture,
                new Rect((bounds.xMin - grid.xMin) / grid.width, (bounds.yMin - grid.yMin) / grid.height,
                    bounds.width / grid.width, bounds.height / grid.height));
        }

        private void DrawMarker(Vector2 position, Vector2 size, float rotation, Color color, bool selected)
        {
            Vector2 point = ToGui(position);
            Matrix4x4 original = GUI.matrix;
            GUIUtility.RotateAroundPivot(rotation, point);
            if (selected)
                EditorGUI.DrawRect(new Rect(point - (size + Vector2.one * 4) / 2, size + Vector2.one * 4), Color.white);
            EditorGUI.DrawRect(new Rect(point - size / 2, size), color);
            GUI.matrix = original;
        }

        private void HandleInput(Event current)
        {
            if (current.keyCode == KeyCode.Space && !EditorGUIUtility.editingTextField &&
                (current.type == EventType.KeyDown || current.type == EventType.KeyUp))
            {
                _space = current.type == EventType.KeyDown;
                current.Use();
            }
            Vector2 local = current.mousePosition - _canvas.position;
            bool inside = _canvas.Contains(current.mousePosition);
            bool mouseEvent = current.isMouse;
            Vector2 world = ToWorld(local);
            if (current.type == EventType.MouseUp && (_stroke || _drag || _panning))
            {
                _stroke = _drag = _panning = false;
                current.Use();
            }
            else if (inside && current.type == EventType.ScrollWheel)
            {
                _zoom = Mathf.Clamp(_zoom * Mathf.Pow(1.12f, -current.delta.y), .25f, 32);
                _pan += local - ToGui(world);
                current.Use();
            }
            else if (inside && current.type == EventType.MouseDown &&
                (current.button == 2 || current.button == 0 && (_panTool || _space)))
            {
                _panning = true;
                current.Use();
            }
            else if (current.type == EventType.MouseDrag && _panning)
            {
                _pan += current.delta;
                current.Use();
            }
            else if (inside && current.type == EventType.MouseDown && current.button == 0 &&
                _visible[(int)_layer] && _map.Bounds.Contains(world))
            {
                if (_erase || UsesGridBrush)
                {
                    _stroke = true;
                    _dragRecorded = false;
                    _previous = world;
                    ApplyBrush(world);
                }
                else
                    StartPlacement(world);
                current.Use();
            }
            else if (inside && current.type == EventType.MouseDrag && (_stroke || _drag))
            {
                if (_stroke && _map.Bounds.Contains(world))
                    ApplyBrush(world);
                else if (_drag && _map.Bounds.Contains(world))
                    MoveSelected(world);
                current.Use();
            }
            if ((inside || _panning) && mouseEvent)
                Repaint();
        }

        /// <summary>沿拖动轨迹连续擦除，整个笔划共用一次撤销记录。</summary>
        private void ApplyBrush(Vector2 world)
        {
            if (UsesGridBrush)
            {
                RecordStroke();
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(_previous, world) / Mathf.Max(1, _radius / 2f)));
                for (int i = 1; i <= steps; i++)
                    Paint(Vector2.Lerp(_previous, world, (float)i / steps));
            }
            else
            {
                Vector2 movement = world - _previous;
                float lengthSquared = movement.sqrMagnitude;
                float radiusSquared = _radius * _radius;
                bool Hit(Vector2 position)
                {
                    Vector2 offset = position - _previous;
                    float fraction = lengthSquared > 0f
                        ? Mathf.Clamp01(Vector2.Dot(offset, movement) / lengthSquared)
                        : 0f;
                    return (offset - movement * fraction).sqrMagnitude <= radiusSquared;
                }

                switch (_layer)
                {
                    case Layer.Buildings:
                        EraseItems(_map.Buildings, building => Hit(building.Position));
                        EraseItems(_map.Facilities, facility => Hit(facility.Position));
                        break;
                    case Layer.Enemies:
                        EraseItems(_map.EnemyPoints, Hit);
                        break;
                    case Layer.Guards:
                        EraseItems(_map.GuardPoints, point => Hit(point.Position));
                        break;
                }
            }
            _previous = world;
        }

        private void EraseItems<T>(List<T> items, Predicate<T> hit)
        {
            if (!_dragRecorded && !items.Exists(hit))
                return;
            RecordStroke();
            if (items.RemoveAll(hit) > 0)
                _selected = -1;
        }

        private void RecordStroke()
        {
            if (_dragRecorded)
                return;
            Checkpoint();
            _dragRecorded = true;
        }

        private void Paint(Vector2 center)
        {
            var cells = _layer == Layer.Terrain ? _map.RiverCells : _map.SafeCells;
            RectInt grid = _map.Grid;
            int minX = Mathf.Max(grid.xMin, Mathf.FloorToInt(center.x - _radius));
            int minY = Mathf.Max(grid.yMin, Mathf.FloorToInt(center.y - _radius));
            int maxX = Mathf.Min(grid.xMax - 1, Mathf.FloorToInt(center.x + _radius));
            int maxY = Mathf.Min(grid.yMax - 1, Mathf.FloorToInt(center.y + _radius));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    if ((new Vector2(x + .5f, y + .5f) - center).sqrMagnitude > _radius * _radius)
                        continue;
                    var cell = new Vector2Int(x, y);
                    if (_erase)
                        cells.Remove(cell);
                    else
                        cells.Add(cell);
                }
            _safetyPreview.Dirty = _riverPreview.Dirty = true;
        }

        private void StartPlacement(Vector2 world)
        {
            IReadOnlyList<Vector2> points = _layer switch
            {
                Layer.Buildings when _facilityMode => _map.Facilities.Select(facility => facility.Position).ToArray(),
                Layer.Buildings => _map.Buildings.Select(building => building.Position).ToArray(),
                Layer.Guards => _map.GuardPoints.Select(point => point.Position).ToArray(),
                _ => _map.EnemyPoints
            };
            _selected = -1;
            float distance = 13 * 13;
            for (int i = points.Count - 1; i >= 0; i--)
            {
                float candidate = (points[i] - world).sqrMagnitude * Scale * Scale;
                if (candidate >= distance)
                    continue;
                distance = candidate;
                _selected = i;
            }
            if (_selected >= 0)
            {
                _drag = true;
                _dragRecorded = false;
                return;
            }
            if (_layer == Layer.Buildings && _facilityMode)
            {
                UpdateFacility(world, _placementQuarterTurns, recordUndo: true);
                return;
            }
            if (_layer == Layer.Buildings && !MapEditorExport.IsBuildingPrefab(_prefab))
            {
                _error = "请在右侧选择建筑预制体。";
                return;
            }
            if (_layer == Layer.Guards && (_guardEnemyIds == null || Array.IndexOf(_guardEnemyIds, _guardPlacementEnemyId) < 0))
            {
                _error = "请在右侧选择有效的驻守敌人。";
                return;
            }
            _error = null;
            Checkpoint();
            if (_layer == Layer.Buildings)
            {
                _selected = _map.Buildings.Count;
                _map.Buildings.Add(new MapEditorData.Building
                {
                    Guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(_prefab)),
                    Position = world
                });
            }
            else if (_layer == Layer.Guards)
            {
                _selected = _map.GuardPoints.Count;
                _map.GuardPoints.Add(new MapGuardSpawnPoint(world, _guardPlacementEnemyId));
            }
            else
            {
                _selected = _map.EnemyPoints.Count;
                _map.EnemyPoints.Add(world);
            }
        }

        private void MoveSelected(Vector2 world)
        {
            if (_layer == Layer.Buildings && _facilityMode)
            {
                if (UpdateFacility(world, _map.Facilities[_selected].QuarterTurns, !_dragRecorded))
                    _dragRecorded = true;
                return;
            }
            if (!_dragRecorded)
            {
                Checkpoint();
                _dragRecorded = true;
            }
            if (_layer == Layer.Buildings)
            {
                MapEditorData.Building item = _map.Buildings[_selected];
                item.Position = world;
                _map.Buildings[_selected] = item;
            }
            else if (_layer == Layer.Guards)
            {
                var point = _map.GuardPoints[_selected];
                _map.GuardPoints[_selected] = new MapGuardSpawnPoint(world, point.EnemyId);
            }
            else
                _map.EnemyPoints[_selected] = world;
        }

        private void RemoveSelected()
        {
            Checkpoint();
            if (_layer == Layer.Buildings && _facilityMode)
                _map.Facilities.RemoveAt(_selected);
            else if (_layer == Layer.Buildings)
                _map.Buildings.RemoveAt(_selected);
            else if (_layer == Layer.Guards)
                _map.GuardPoints.RemoveAt(_selected);
            else
                _map.EnemyPoints.RemoveAt(_selected);
            _selected = -1;
        }

        private bool UpdateFacility(Vector2 position, byte quarterTurns, bool recordUndo)
        {
            var placement = new MapFacilityPlacement(MapFacilityPlacement.BarricadeId, position, quarterTurns);
            Rect footprint = placement.Footprint;
            if (!MapEditorData.ContainsFacility(_map.Bounds, placement) ||
                _map.Facilities.Where((_, index) => index != _selected).Any(other => footprint.Overlaps(other.Footprint)))
            {
                _error = "路障超出地图范围或与其他路障重叠。";
                return false;
            }
            _error = null;
            if (recordUndo) Checkpoint();
            if (_selected < 0)
            {
                _selected = _map.Facilities.Count;
                _map.Facilities.Add(placement);
            }
            else _map.Facilities[_selected] = placement;
            return true;
        }

        private void Checkpoint()
        {
            _undo.Add(CopyMap(_map));
            if (_undo.Count > 24)
                _undo.RemoveAt(0);
            _redo.Clear();
            hasUnsavedChanges = true;
            _safetyPreview.Dirty = _riverPreview.Dirty = true;
        }

        private void Restore(List<MapEditorData> from, List<MapEditorData> to)
        {
            to.Add(_map);
            _map = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            _selected = -1;
            hasUnsavedChanges = true;
            _safetyPreview.Dirty = _riverPreview.Dirty = true;
            SyncSize();
        }

        private static MapEditorData CopyMap(MapEditorData map)
        {
            var copy = new MapEditorData { Id = map.Id, Width = map.Width, Height = map.Height };
            copy.SafeCells.UnionWith(map.SafeCells);
            copy.RiverCells.UnionWith(map.RiverCells);
            copy.Buildings.AddRange(map.Buildings);
            copy.Facilities.AddRange(map.Facilities);
            copy.EnemyPoints.AddRange(map.EnemyPoints);
            copy.GuardPoints.AddRange(map.GuardPoints);
            return copy;
        }

        private static bool ValidSize(int width, int height) => width >= 1 && height >= 1 &&
            width <= MapEditorData.MaxSize && height <= MapEditorData.MaxSize;

        private void SyncSize()
        {
            _width = _map.Width;
            _height = _map.Height;
        }

        private float Scale => Mathf.Max(.01f, Mathf.Min((_canvas.width - 24) / _map.Width,
            (_canvas.height - 24) / _map.Height) * _zoom);
        private Vector2 Origin => _canvas.size / 2 + _pan;
        private Vector2 ToGui(Vector2 world) => Origin + new Vector2(world.x, -world.y) * Scale;
        private Vector2 ToWorld(Vector2 point)
        {
            Vector2 offset = (point - Origin) / Scale;
            return new Vector2(offset.x, -offset.y);
        }

        private Rect ToGuiRect(Rect world) =>
            new Rect(ToGui(new Vector2(world.xMin, world.yMax)), world.size * Scale);
    }
}
