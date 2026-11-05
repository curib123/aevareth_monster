using System;

namespace Aevareth.Adventure
{
    public static partial class BattleSkills
    {
        private static void AddVariants(MapElement element, BattleSkill[] skills)
        {
            string[][] names =
            {
                new[] { "Seed Lance", "Bramble Feast", "Earthguard", "Cleansing Grove", "Eroding Roots", "Worldroot Rupture" },
                new[] { "Pressure Needle", "Leeching Current", "Deepwater Guard", "Purifying Tide", "Eroding Rain", "Abyssal Rupture" },
                new[] { "Cinder Lance", "Phoenix Fang", "Furnace Focus", "Ash Renewal", "Molten Armor", "Caldera Rupture" },
                new[] { "Vacuum Needle", "Siphon Talon", "Cloudguard", "Clear Skies", "Shearing Gust", "Heavens Divide" },
                new[] { "Arc Needle", "Battery Bite", "Circuit Guard", "Grounding Ward", "Ion Corrosion", "Thunderbreak" },
                new[] { "Permafrost Lance", "Rime Leech", "Crystal Focus", "Thawing Ward", "Brittle Armor", "Glacial Rupture" },
                new[] { "Prismatic Needle", "Dawn Renewal", "Sunward Guard", "Purifying Halo", "Revealing Ray", "Daybreak Judgment" },
                new[] { "Shadow Needle", "Night Feast", "Veiled Guard", "Void Cleansing", "Hollow Armor", "Oblivion Rupture" },
                new[] { "Caustic Needle", "Parasitic Fang", "Venom Focus", "Antidote Ward", "Corrosive Bloom", "Plague Rupture" },
                new[] { "Thought Needle", "Essence Palm", "Mindguard", "Lucid Ward", "Fractured Armor", "Reality Break" }
            };
            int[] power = { 100, 180, 0, 0, 55, 300 };
            int[] cost = { 10, 15, 20, 20, 20, 40 };
            int[] cooldown = { 1, 0, 2, 3, 4, 4 };
            int[] levels = { 1, 1, 1, 1, 20, 80 };
            for (int i = 0; i < 6; i++)
            {
                string name = names[(int)element][i];
                SkillKind kind = skills[i].Kind;
                StatusKind status = i == 2 ? skills[2].Status == StatusKind.Focus ? StatusKind.Guard : StatusKind.Focus :
                    i == 4 ? StatusKind.Sunder : StatusKind.None;
                // Preserve the three authored exceptions; other statuses inherit their original count as hits.
                int hitDuration = element == MapElement.Grass && i == 2 ? 2 :
                    element == MapElement.Electric && i == 4 ? 3 : element == MapElement.Fire && i == 3 ? 6 : 0;
                skills[i + 6] = new BattleSkill(element.ToString().ToLowerInvariant() + "-" + name.ToLowerInvariant().Replace(' ', '-'),
                    name, element, cost[i], power[i], kind, status, i >= 2 && i <= 4 ? 2 : 0,
                    cooldown[i], levels[i], (SkillBehavior)(i + 1),
                    i == 0 || i == 1 ? 8 : i == 4 ? 12 : i == 5 ? 24 : 0,
                    i == 2 || i == 3 ? 2 : 0, i == 5 ? 2 : 1, hitDuration);
            }
        }
    }
}
