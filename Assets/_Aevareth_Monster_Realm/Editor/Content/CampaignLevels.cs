using System;
namespace Aevareth.Adventure
{
    /// <summary>One configured level envelope for original encounters and the expanded finite story trials.</summary>
    public static class CampaignLevels
    {
        public static int At(int world,double fraction)
        {
            var rules=GameBalance.Current;int low=rules.CampaignMinimum(world),high=rules.CampaignMaximum(world);
            return low+(int)Math.Round((high-low)*Math.Max(0,Math.Min(1,fraction)),MidpointRounding.AwayFromZero);
        }
        public static int For(MapDefinition map,MapNodeDefinition node,RealmAdventureCatalog catalog)
        {
            int world=Array.IndexOf(RealmAdventureContent.WorldIds,map.Id);if(world<0)return node.Level;
            switch(node.Id)
            {
                case "wild-meadow":return At(world,.10);
                case "wild-canopy":return At(world,.40);
                case "wild-ruins":return At(world,.70);
                case "sentinel":return At(world,.85);
                case "guardian":return At(world,1);
                case "sparring":return At(world,.35);
                case "rival":return At(world,.60);
                // This return encounter is earned during the Water lantern story, after Land's first guardian.
                case "root-warden":return world==0?At(1,.60):node.Level;
            }
            if(catalog!=null)
            {
                var acts=RealmAdventureContent.MainActs(catalog,map.Id);
                for(int i=0;i<acts.Length;i++)
                {
                    if(node.Id=="adv-"+acts[i].Id+"-trial-a")return At(world,new[]{.15,.40,.65}[Math.Min(i,2)]);
                    if(node.Id=="adv-"+acts[i].Id+"-trial-b")return At(world,new[]{.25,.50,.75}[Math.Min(i,2)]);
                }
            }
            return node.Level;
        }
    }
}
