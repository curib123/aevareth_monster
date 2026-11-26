using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// The authored scenes shown behind the title and loading screens: one painted backdrop per world with that world's
    /// guide and trainer portraits and a few of its native monsters at chosen evolution stages. It references only the
    /// sprites it shows, so opening a loading screen never loads every monster stage in the game.
    /// </summary>
    public sealed class WorldSceneCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class MonsterShot
        {
            public string MonsterId;
            [Tooltip("Front sprites at the evolution stages to show, earliest first. One is picked at random.")]
            public Sprite[] Stages = Array.Empty<Sprite>();
            [Tooltip("Active evolution stage of each sprite above; later stages stand taller.")]
            public int[] StageNumbers = Array.Empty<int>();
            [Tooltip("Normalized visible-body rectangle of each sprite (0-1, origin bottom left), from the shared monster sizing data.")]
            public Rect[] Visible = Array.Empty<Rect>();
        }

        [Serializable]
        public sealed class Entry
        {
            public string WorldId;
            public string DisplayName;
            [Tooltip("Portrait painting that covers the whole screen.")]
            public Sprite Background;
            [Tooltip("The background already contains its characters, so no NPC or monster is placed over it.")]
            public bool HideCharacters;
            public Sprite[] Npcs = Array.Empty<Sprite>();
            public MonsterShot[] Monsters = Array.Empty<MonsterShot>();
        }

        public Entry[] Entries = Array.Empty<Entry>();

        public int IndexOf(string worldId)
        {
            if (string.IsNullOrEmpty(worldId) || Entries == null) return -1;
            for (int i = 0; i < Entries.Length; i++)
                if (Entries[i] != null && string.Equals(Entries[i].WorldId, worldId, StringComparison.Ordinal)) return i;
            return -1;
        }
    }
}
