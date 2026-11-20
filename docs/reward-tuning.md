# Reward tuning

Rewards are committed through the existing world progress transaction. A chest or other one-time node is paid once; changing its data does not pay it again to players who already completed it. Existing saves and item IDs remain in use.

## Exploration chests

Open `Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset` in the Unity Inspector and find the `treasure-hollow` node. `Reward Coins` sets its coins. Enable `Use Custom Treasure Rewards` and enter zero, one, or two distinct item IDs and positive counts under `Treasure Rewards`. The IDs and sprites come from `Resources/Aevareth/Commerce/CommerceCatalog.asset`. The authored panel has two item slots plus coins; invalid IDs, missing sprites, duplicate IDs, nonpositive counts, or more than two entries prevent a new claim until corrected. With the override off, existing maps retain the original one Vital Draught and one Greater Vital Draught bundle. No scene or prefab rebuild is needed to tune these values.

The Verdant Foxfire Cache gives 75 coins, one Vital Draught, and one Greater Vital Draught. Their current shop prices are 20 and 45 coins respectively, so the bundle is worth 140 coins at shop prices. Previously it was worth 155. This makes the optional cache useful without providing as much immediate currency as before. Already collected caches stay collected.

## Other rewards

An Ancient Guardian configured for `GuardianVictory` is awarded in the same
atomic transaction as its boss victory. Its claim is recorded once, including
after the guardian is removed from the collection. Collection capacity is
checked before an unclaimed reward battle. Guardian Prism rewards retain their
separate existing claims.

In `Resources/Aevareth/Adventure/GameBalance.asset`, `Repeat Wild Coins`, `Repeat Trainer Coins`, and `Repeat Boss Coins` control repeat battle payouts. They are currently 12, 22, and 40 respectively. At the current 30-coin prism price, three repeat wild victories buy one prism. First victory coin amounts remain on each map node. Adventure activity rewards are authored on their world story assets and use the existing activity transaction. Shop prices and item definitions are in CommerceCatalog.

## Monster EXP

Wild wins, including successful captures, and trainer wins grant one EXP pool. Enemy level, difficulty tier and trainer category determine the pool. Each additional trainer opponent contributes 65% of its standalone award after the highest-value opponent. The party splits the pool by meaningful battle contribution. The two required battles in each Falling Star chapter have a bounded first-win budget that keeps the story playable without mandatory rematches. The chapter duel's first win raises the lead to its Guardian's level, less `Guardian Ready Gap` (0; Emerald Falls keeps a one-level opening gap). The Guardian's first win raises it to the next world's minimum plus `Next World Arrival Offset` (4), the level of that world's chapter duel. Both are in GameBalance.

Companions also earn EXP by consuming growth items. Walking, discovery, quest completion and rest leave EXP unchanged. Rest still restores HP and skill uses. The level cap is 100.

This is a starting economy tuning based on existing shop prices, not a measured full-campaign or device playtest. Ten authored platformer courses are present, while availability and completion remain subject to the current world/course gates. The same GameBalance asset exposes `Guardian Prism Reward`, `Lantern Tonic Reward`, `Lantern Vial Reward`, `Codex Reward Coins`, and `Codex Reward Prisms`. The Codex arrays correspond to the existing 10, 25, and 50 companion milestones; keep exactly three entries in each array. Those thresholds and their saved claim identities stay fixed. Invalid GameBalance settings prevent the balance asset from loading. Prism rewards are distributed across the existing element order. Amounts must be nonnegative; guardian, lantern, and Codex prism counts are capped at 1,000. The reward panel supports at most two distinct item types per chest unless its authored UI is extended.
