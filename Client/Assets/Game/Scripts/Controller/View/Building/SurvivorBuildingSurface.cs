using UnityEngine;

namespace Game
{
    /// <summary>幸存者建筑表面，负责接收地图视线状态并更新建筑显示。</summary>
    public sealed class SurvivorBuildingSurface : MonoBehaviour
    {
        /// <summary>由场地预制件引用，随场地一起收集的透明表面材质。</summary>
        public Material TransparentMaterial;
        /// <summary>屋顶按面覆盖，竖墙在挡住可见区域时按连续墙段覆盖。</summary>
        public bool RevealInterior = true;

        private const float VisibleOpacity = .48f;
        private static readonly int SightId = Shader.PropertyToID("_BuildingSight");
        private static readonly int OriginId = Shader.PropertyToID("_BuildingSightOrigin");
        private static readonly int GroundId = Shader.PropertyToID("_BuildingSightGroundHeight");
        private static readonly int WallHeightId = Shader.PropertyToID("_BuildingSightWallHeight");
        private static readonly int OpacityId = Shader.PropertyToID("_BuildingSightOpacity");

        private MeshRenderer surface;
        private Material original;
        private Material faded;
        private MaterialPropertyBlock block;
        private MaterialPropertyBlock originalBlock;
        private float opacity = 1f;
        private float wallHeight;

        /// <summary>使用正式建筑表面的世界范围作为视野足迹。</summary>
        internal Bounds SightBounds => GetComponent<MeshRenderer>().bounds;

        internal bool IsInRange(Vector3 eye, float radius)
        {
            if (!isActiveAndEnabled || TransparentMaterial == null) return false;
            if (surface == null) surface = GetComponent<MeshRenderer>();
            if (surface == null) return false;
            var bounds = surface.bounds;
            return bounds.SqrDistance(new Vector3(eye.x, bounds.center.y, eye.z)) <= radius * radius;
        }

        /// <summary>仅根据共享场地视线改变本表面的材质表现。</summary>
        internal void ApplyVisibility(SurvivorVisibilityField sight, float seconds)
        {
            if (faded == null)
            {
                original = surface.sharedMaterial;
                wallHeight = RevealInterior ? 0f : surface.bounds.size.y;
                faded = new Material(TransparentMaterial) { hideFlags = HideFlags.DontSave };
                faded.CopyMatchingPropertiesFromMaterial(original);
                block ??= new MaterialPropertyBlock();
                originalBlock ??= new MaterialPropertyBlock();
                surface.GetPropertyBlock(originalBlock);
                surface.sharedMaterial = faded;
            }
            opacity = Mathf.MoveTowards(opacity, VisibleOpacity, Mathf.Max(0f, seconds) * 4f);
            surface.GetPropertyBlock(block);
            block.SetTexture(SightId, sight.Texture);
            block.SetVector(OriginId, sight.Origin);
            block.SetFloat(GroundId, sight.GroundHeight);
            block.SetFloat(WallHeightId, wallHeight);
            block.SetFloat(OpacityId, opacity);
            surface.SetPropertyBlock(block);
        }

        /// <summary>还原原材质和原属性，避免卸载后残留透明设置。</summary>
        public void Restore()
        {
            if (faded == null) return;
            if (surface != null)
            {
                surface.sharedMaterial = original;
                surface.SetPropertyBlock(originalBlock);
            }
            if (Application.isPlaying) Destroy(faded);
            else DestroyImmediate(faded);
            faded = null;
            original = null;
            opacity = 1f;
        }

        private void OnDisable() => Restore();
    }
}
