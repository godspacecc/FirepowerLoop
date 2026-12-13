using QFramework;

namespace Game
{
    /// <summary>玩家身份模型，负责保存本地玩家跨地图使用的 UnitId。</summary>
    public sealed class PlayerModel : AbstractModel
    {
        public const int LocalPlayerUnitId = 1;

        public int PlayerUnitId => LocalPlayerUnitId;

        protected override void OnInit()
        {
        }
    }
}
