using UnityEngine;
namespace Game
{
 public sealed partial class EnemyView
 {
  /// <summary>随敌人资源加载的附魔圆环模板，使用敌人资源中的共享材质。</summary>
  [SerializeField] private LineRenderer survivorEnchantRingTemplate;
  public LineRenderer SurvivorEnchantRingTemplate=>survivorEnchantRingTemplate;
  /// <summary>最多显示三种附魔效果；显示内容来自敌人当前状态。</summary>
  private LineRenderer[] enchantReceived;
  /// <summary>重复刷新只更新现有圆环；蓝色护盾环显示附魔护盾，不改变原有装备。</summary>
  public void SetSurvivorEnchantment(SurvivorEnchantSnapshot state)
  {
   if(survivorEnchantRingTemplate==null)return;
   // 没有附魔时不创建特效；大量敌人出现时，只为实际获得附魔的敌人创建特效环。
   if(enchantReceived==null&&state.HealthStacks<=0&&state.SpeedStacks<=0&&state.ShieldRemaining<=0)return;
   if(enchantReceived==null)
   {
    enchantReceived=new LineRenderer[3];
    for(int i=0;i<3;i++)
    {
     var ring=Instantiate(survivorEnchantRingTemplate,transform,false);ring.name="EnchantReceived"+i;
     ring.transform.localPosition=new Vector3(0,.035f+i*.008f,0);ring.transform.localScale=Vector3.one*(.48f+i*.12f);
     ApplyEnchantColor(ring,i);ring.gameObject.SetActive(true);enchantReceived[i]=ring;
    }
   }
   enchantReceived[0].enabled=state.HealthStacks>0;enchantReceived[1].enabled=state.SpeedStacks>0;enchantReceived[2].enabled=state.ShieldRemaining>0;
  }
  /// <summary>与采用预览一致的生命红、迅捷绿、附魔盾蓝。</summary>
  internal static Color SurvivorEnchantColor(int kind)=>kind==0?new Color(.8f,.14f,.22f):kind==1?new Color(.12f,.65f,.25f):new Color(.15f,.4f,.95f);
  /// <summary>URP无光照材质通过属性块染色，避免修改共享白色模板。</summary>
  internal static void ApplyEnchantColor(LineRenderer ring,int kind)
  {var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",SurvivorEnchantColor(kind));ring.SetPropertyBlock(block);ring.startColor=ring.endColor=Color.white;}
  /// <summary>死亡、休眠、回池及新用途统一隐藏，不反写规则。</summary>
  private void ResetSurvivorEnchantment(){if(enchantReceived!=null)foreach(var ring in enchantReceived)if(ring!=null)ring.enabled=false;}
 }
}
