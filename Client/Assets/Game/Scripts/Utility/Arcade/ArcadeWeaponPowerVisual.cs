using System;

namespace Game
{
    /// <summary>在外观资源名中记录发射时的强化等级，不改变武器或弹丸类型。</summary>
    internal static class ArcadeWeaponPowerVisual
    {
        /// <summary>在资源名后添加红级或紫级标记。</summary>
        public static string WithLevel(string resource,int level)
            =>string.IsNullOrEmpty(resource)?resource:resource+(level>=2?"#Purple":level==1?"#Red":"");

        /// <summary>从资源名中移除强化标记，并返回对应等级。</summary>
        public static string Split(string resource,out int level)
        {
            level=0;if(string.IsNullOrEmpty(resource))return resource;
            if(resource.EndsWith("#Purple",StringComparison.Ordinal)){level=2;return resource.Substring(0,resource.Length-7);}
            if(resource.EndsWith("#Red",StringComparison.Ordinal)){level=1;return resource.Substring(0,resource.Length-4);}
            return resource;
        }
    }
}
