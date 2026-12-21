using System.IO;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Settings
{
    [TestClass]
    public class ProfileSettingsStoreTests
    {
        // NATOTone is off by default, so "true" shows that the saved settings survived.
        private const string Saved = "[Client Settings]\nNATOTone=true\n";

        private readonly GlobalSettingsStore _global = GlobalSettingsStore.Instance;

        [TestInitialize]
        public void SaveTwoProfiles()
        {
            File.WriteAllText(PathOf("bob.cfg"), Saved);
            File.WriteAllText(PathOf("alice.cfg"), Saved);
            _global.SetClientSetting(GlobalSettingsKeys.SettingsProfiles, new[] { "default", "bob", "alice" });
        }

        [TestCleanup]
        public void RemoveProfiles()
        {
            _global.SetClientSetting(GlobalSettingsKeys.SettingsProfiles, new[] { "default" });
            foreach (var name in new[] { "bob", "alice", "carol" })
            {
                File.Delete(PathOf(name + ".cfg"));
                File.Delete(PathOf(name + ".cfg.bak"));
            }
        }

        [TestMethod]
        public void RenamingToTheSameNameKeepsTheProfile()
        {
            var store = new ProfileSettingsStore(_global);

            Assert.IsTrue(store.RenameProfile("bob", "bob"));

            AssertSavedProfile("bob");
        }

        [TestMethod]
        public void RenamingOnlyTheCapitalsKeepsTheBindings()
        {
            var store = new ProfileSettingsStore(_global);

            Assert.IsTrue(store.RenameProfile("bob", "Bob"));

            AssertSavedProfile("Bob");
            CollectionAssert.DoesNotContain(store.GetProfiles(), "bob");
        }

        [TestMethod]
        public void RenamingToANewNameMovesTheProfile()
        {
            var store = new ProfileSettingsStore(_global);

            Assert.IsTrue(store.RenameProfile("bob", "carol"));

            AssertSavedProfile("carol");
            Assert.IsFalse(File.Exists(PathOf("bob.cfg")));
        }

        [TestMethod]
        public void ANameInUseIsRefusedAndNothingIsOverwritten()
        {
            var store = new ProfileSettingsStore(_global);
            var globalBefore = File.ReadAllText(PathOf("global.cfg"));

            // global.cfg holds the main settings, in the same folder as the profiles.
            foreach (var name in new[] { "alice", "ALICE", "default", "global" })
            {
                Assert.IsFalse(store.AddNewProfile(name), "create " + name);
                Assert.IsFalse(store.CopyProfile("bob", name), "copy " + name);
                Assert.IsFalse(store.RenameProfile("bob", name), "rename " + name);
            }

            store.CurrentProfileName = "alice";
            store.Save();

            AssertSavedProfile("alice");
            AssertSavedProfile("bob");
            Assert.AreEqual(globalBefore, File.ReadAllText(PathOf("global.cfg")));
        }

        [TestMethod]
        public void ADamagedProfileIsBackedUpAndReported()
        {
            const string damaged = "[Client Settings\nNATOTone=true\n";
            File.WriteAllText(PathOf("bob.cfg"), damaged);

            var store = new ProfileSettingsStore(_global);

            Assert.AreEqual(damaged, File.ReadAllText(PathOf("bob.cfg.bak")));
            CollectionAssert.AreEqual(new[] { "bob" }, store.DamagedProfiles);
            AssertSavedProfile("alice");
        }

        // Checks what the next start would load.
        private void AssertSavedProfile(string name)
        {
            var restarted = new ProfileSettingsStore(_global);
            CollectionAssert.Contains(restarted.GetProfiles(), name);
            restarted.CurrentProfileName = name;
            Assert.IsTrue(restarted.GetClientSettingBool(ProfileSettingsKeys.NATOTone), name + " lost its settings");
        }

        private string PathOf(string file) => Path.Combine(_global.Path, file);
    }
}
