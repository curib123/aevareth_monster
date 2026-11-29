using System;
using System.IO;
using Aevareth.Core;
using NUnit.Framework;

namespace Aevareth.Tests.PlayMode
{
    public sealed class JourneyProfileFileScopeTests
    {
        [Test, Combinatorial]
        public void RotatingBackupsAreIsolatedAndRestored(
            [Values(false, true)] bool world,
            [Values(0, 1, 3)] int existingSlots,
            [Values(false, true)] bool failInsideScope)
        {
            string path = world ? JourneySavePaths.WorldPath : JourneySavePaths.ProfilePath;
            // The outer scope protects whatever the validation session had before this fixture.
            using (var original = new JourneyProfileFileScope(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                byte[] document = { 1, 2, 3, 4 };
                File.WriteAllBytes(path, document);
                for (int index = 1; index <= existingSlots; index++)
                    File.WriteAllBytes(Slot(path, index), new[] { (byte)index, (byte)17 });
                string retained = path + ".backup-scope-existing-" + Guid.NewGuid().ToString("N");
                string created = path + ".backup-scope-new-" + Guid.NewGuid().ToString("N");
                File.WriteAllText(retained, "historical backup");

                Action useScope = () =>
                {
                    using (var scope = new JourneyProfileFileScope(path))
                    {
                        Assert.That(File.Exists(path), Is.False);
                        for (int index = 1; index <= 3; index++)
                            Assert.That(File.Exists(Slot(path, index)), Is.False, "A test must start without inherited autosave slots.");
                        Assert.That(File.ReadAllText(retained), Is.EqualTo("historical backup"));
                        File.WriteAllText(path, "test document");
                        for (int index = 1; index <= 3; index++)
                            File.WriteAllText(Slot(path, index), "test autosave " + index);
                        File.WriteAllText(created, "test retained backup");
                        if (failInsideScope) throw new InvalidOperationException("Simulated scene-test failure.");
                    }
                };
                if (failInsideScope) Assert.Throws<InvalidOperationException>(() => useScope());
                else useScope();

                Assert.That(File.ReadAllBytes(path), Is.EqualTo(document));
                for (int index = 1; index <= 3; index++)
                {
                    if (index <= existingSlots)
                        Assert.That(File.ReadAllBytes(Slot(path, index)), Is.EqualTo(new[] { (byte)index, (byte)17 }));
                    else Assert.That(File.Exists(Slot(path, index)), Is.False, "A newly created slot must not escape the test.");
                }
                Assert.That(File.ReadAllText(retained), Is.EqualTo("historical backup"));
                Assert.That(File.Exists(created), Is.False);
            }
        }

        private static string Slot(string path, int index) => path + ".backup-autosave-" + index;
    }
}
