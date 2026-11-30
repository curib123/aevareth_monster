using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Core;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Each scenario gets fresh ad history, just as it gets fresh world/profile files.</summary>
    internal sealed class AdTestStorageScope : IDisposable
    {
        private readonly Dictionary<string, byte[]> _originals = new Dictionary<string, byte[]>();
        public AdTestStorageScope()
        {
            ValidationSession.RequireSafeStorage();
            foreach (string name in new[] { "ads-frequency.json", "ads-analytics.json", "development-ad-reward.json" })
                foreach (string suffix in new[] { "", ".tmp" })
                {
                    string path = Path.Combine(JourneySavePaths.DirectoryPath, name + suffix);
                    _originals.Add(path, File.Exists(path) ? File.ReadAllBytes(path) : null);
                }
            foreach (string path in _originals.Keys) if (File.Exists(path)) File.Delete(path);
        }
        public void Dispose()
        {
            foreach (var original in _originals)
            {
                if (File.Exists(original.Key)) File.Delete(original.Key);
                if (original.Value != null) File.WriteAllBytes(original.Key, original.Value);
            }
            _originals.Clear();
        }
    }
}
