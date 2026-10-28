using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.UI
{
    [Serializable] public sealed class DialogueLine
    {
        public string Speaker;
        public Sprite Portrait;
        public string Expression;
        [TextArea(3, 10)] public string Text;
    }

    [Serializable] public sealed class DialogueExpression
    {
        public string Name;
        public Sprite Portrait;
    }

    [Serializable] public sealed class DialogueCharacter
    {
        public string Name;
        public Sprite Portrait;
        public DialogueExpression[] Expressions = Array.Empty<DialogueExpression>();
    }

    [Serializable] public sealed class StoryConversation
    {
        public string Key;
        public DialogueLine[] Lines = Array.Empty<DialogueLine>();
    }

    [CreateAssetMenu(menuName = "Aevareth/Story Dialogue Catalog")]
    public sealed class StoryDialogueCatalog : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/UI/StoryDialogueCatalog";
        public StoryConversation[] Conversations = Array.Empty<StoryConversation>();
        public DialogueCharacter[] Characters = Array.Empty<DialogueCharacter>();
        private Dictionary<string, StoryConversation> _lookup;

        public DialogueLine[] Resolve(string key, string speaker, Sprite portrait, string text)
        {
            if (_lookup == null)
            {
                _lookup = new Dictionary<string, StoryConversation>(StringComparer.Ordinal);
                foreach (var conversation in Conversations)
                    if (conversation != null && !string.IsNullOrEmpty(conversation.Key)) _lookup[conversation.Key] = conversation;
            }
            if (!string.IsNullOrEmpty(key) && _lookup.TryGetValue(key, out var authored) && authored.Lines != null && authored.Lines.Length > 0)
                return authored.Lines;
            return new[] { new DialogueLine { Speaker = speaker, Portrait = portrait, Text = text ?? string.Empty } };
        }

        public Sprite PortraitFor(DialogueLine line)
        {
            foreach (var character in Characters)
            {
                if (character == null || character.Name != line.Speaker) continue;
                foreach (var expression in character.Expressions ?? Array.Empty<DialogueExpression>())
                    if (expression != null && expression.Name == line.Expression && expression.Portrait != null) return expression.Portrait;
                return line.Portrait != null ? line.Portrait : character.Portrait;
            }
            return line.Portrait;
        }
        private void OnValidate() => _lookup = null;
    }
}
