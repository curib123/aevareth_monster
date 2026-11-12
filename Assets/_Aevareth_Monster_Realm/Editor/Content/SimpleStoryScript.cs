using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Aevareth.Editor
{
    /// <summary>
    /// One world's short-form story script. It only reads plain text; the explicit authoring tool applies it
    /// to the saved catalogs. Only existing characters may be named as speakers.
    /// </summary>
    public sealed class SimpleStoryScript
    {
        public sealed class Turn { public string Speaker, Text; }

        public sealed class Entry
        {
            public string Key, Speaker, Objective;
            public List<Turn> Prompt = new List<Turn>(), Response = new List<Turn>();
            public int Line;
        }

        public string WorldId, Title;
        public string Lead;
        public readonly Dictionary<string, string> Speakers = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly Dictionary<int, string> ActLead = new Dictionary<int, string>();
        public readonly Dictionary<int, string> ActHelper = new Dictionary<int, string>();
        public readonly Dictionary<int, string> ActThing = new Dictionary<int, string>();
        public string Helper = "your friend", Thing = "this problem";
        public readonly List<Entry> Entries = new List<Entry>();

        private static readonly Regex TurnSpeaker = new Regex(@"^([A-Za-z0-9])> (.*)$", RegexOptions.Singleline);

        public static SimpleStoryScript Parse(string text, string source)
        {
            var script = new SimpleStoryScript();
            int number = 0;
            foreach (string raw in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
            {
                number++;
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (TryHeader(script, line)) continue;
                string[] fields = line.Split('|').Select(f => f.Trim()).ToArray();
                bool shortForm = fields[0].StartsWith("node.", StringComparison.Ordinal) || fields[0].StartsWith("trial.", StringComparison.Ordinal);
                if (fields.Length != (shortForm ? 4 : 5))
                    throw new FormatException(source + ":" + number + " expects " + (shortForm ? 4 : 5) + " fields but has " + fields.Length + ".");
                var entry = new Entry { Key = fields[0], Speaker = script.Alias(fields[1], source, number), Objective = fields[2], Line = number };
                entry.Prompt = script.Turns(fields[3], entry.Speaker, source, number);
                if (!shortForm) entry.Response = script.Turns(fields[4], entry.Speaker, source, number);
                if (script.Entries.Any(e => e.Key == entry.Key)) throw new FormatException(source + ":" + number + " repeats " + entry.Key + ".");
                script.Entries.Add(entry);
            }
            if (string.IsNullOrEmpty(script.WorldId)) throw new FormatException(source + " needs a world: line.");
            return script;
        }

        private static bool TryHeader(SimpleStoryScript script, string line)
        {
            int colon = line.IndexOf(':');
            if (colon < 0 || line.Contains("|")) return false;
            string head = line.Substring(0, colon).Trim(), value = line.Substring(colon + 1).Trim();
            if (head == "world") { script.WorldId = value; return true; }
            if (head == "title") { script.Title = value; return true; }
            if (head == "helper") { script.Helper = value; return true; }
            if (head == "thing") { script.Thing = value; return true; }
            if (head == "lead") { script.Lead = value; return true; }
            if (head.StartsWith("speaker ", StringComparison.Ordinal)) { script.Speakers[head.Substring(8).Trim()] = value; return true; }
            var act = Regex.Match(head, @"^(lead|helper|thing) a(\d)$");
            if (!act.Success) return false;
            int index = int.Parse(act.Groups[2].Value);
            if (act.Groups[1].Value == "lead") script.ActLead[index] = value;
            else if (act.Groups[1].Value == "helper") script.ActHelper[index] = value;
            else script.ActThing[index] = value;
            return true;
        }

        private string Alias(string value, string source, int line)
        {
            if (string.IsNullOrEmpty(value)) return Lead != null && Speakers.TryGetValue(Lead, out var lead) ? lead : string.Empty;
            if (Speakers.TryGetValue(value, out string name)) return name;
            throw new FormatException(source + ":" + line + " names unknown speaker '" + value + "'. Declare it with 'speaker " + value + ": Existing Character'.");
        }

        private List<Turn> Turns(string field, string defaultSpeaker, string source, int line)
        {
            var result = new List<Turn>();
            foreach (string part in field.Split(new[] { " // " }, StringSplitOptions.RemoveEmptyEntries))
            {
                string speaker = defaultSpeaker, body = part.Trim();
                var match = TurnSpeaker.Match(body);
                if (match.Success) { speaker = Alias(match.Groups[1].Value, source, line); body = match.Groups[2].Value.Trim(); }
                result.Add(new Turn { Speaker = speaker, Text = body });
            }
            return result;
        }

        /// <summary>The lines concatenated exactly as the saved source text; each non-final turn keeps one trailing space.</summary>
        public static string Join(IList<Turn> turns) =>
            string.Concat(turns.Select((t, i) => i + 1 < turns.Count ? t.Text + " " : t.Text));

        public Entry Find(string key) => Entries.FirstOrDefault(e => e.Key == key);
    }
}
