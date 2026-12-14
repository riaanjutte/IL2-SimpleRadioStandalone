using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Network
{
    [TestClass]
    public class UpdaterArgumentsTests
    {
        [TestMethod]
        public void BuildWithBetaAndTagUsesSharedContract()
        {
            var arguments = UpdaterArguments.Build(true, "v1.0.4.5-beta.2");

            Assert.AreEqual("-beta -tag \"v1.0.4.5-beta.2\"", arguments);
        }

        [TestMethod]
        public void BuildWithoutBetaOrTagReturnsEmptyString()
        {
            var arguments = UpdaterArguments.Build(false, null);

            Assert.AreEqual(string.Empty, arguments);
        }

        [TestMethod]
        public void ParseReadsBetaAndSeparateTag()
        {
            var arguments = UpdaterArguments.Parse(new[]
            {
                "IL2-SRS-AutoUpdater.exe",
                "-beta",
                "-tag",
                "v1.0.4.5-beta.2"
            });

            Assert.IsTrue(arguments.Beta);
            Assert.AreEqual("v1.0.4.5-beta.2", arguments.ReleaseTag);
        }

        [TestMethod]
        public void ParseReadsTagEqualsForms()
        {
            Assert.AreEqual("v1.0.4.5-beta.2", UpdaterArguments.Parse(new[] {"-tag=v1.0.4.5-beta.2"}).ReleaseTag);
            Assert.AreEqual("v1.0.4.5-beta.2", UpdaterArguments.Parse(new[] {"--tag=v1.0.4.5-beta.2"}).ReleaseTag);
            Assert.AreEqual("v1.0.4.5-beta.2", UpdaterArguments.Parse(new[] {"/tag=v1.0.4.5-beta.2"}).ReleaseTag);
        }

        [TestMethod]
        public void ParseIgnoresMissingTagValue()
        {
            var arguments = UpdaterArguments.Parse(new[] {"-tag", "-beta"});

            Assert.IsTrue(arguments.Beta);
            Assert.IsNull(arguments.ReleaseTag);
        }

        [TestMethod]
        public void BuildAddsTheRepositoryAfterBetaAndTag()
        {
            var arguments = UpdaterArguments.Build(true, "client-v1.0.6.0-asken.1", "Asken/IL2-SimpleRadioStandalone");

            Assert.AreEqual("-beta -tag \"client-v1.0.6.0-asken.1\" -repository \"Asken/IL2-SimpleRadioStandalone\"", arguments);
        }

        [TestMethod]
        public void BuildLeavesOutAnInvalidRepository()
        {
            Assert.AreEqual("-beta", UpdaterArguments.Build(true, null, "not a repository"));
            Assert.AreEqual("-beta", UpdaterArguments.Build(true, null, null));
        }

        [TestMethod]
        public void ParseReadsTheRepositoryInEveryForm()
        {
            foreach (var args in new[]
                     {
                         new[] { "updater.exe", "-repository", "Asken/IL2-SimpleRadioStandalone" },
                         new[] { "updater.exe", "--repository", "Asken/IL2-SimpleRadioStandalone" },
                         new[] { "updater.exe", "/repository", "Asken/IL2-SimpleRadioStandalone" },
                         new[] { "updater.exe", "-repository=Asken/IL2-SimpleRadioStandalone" },
                         new[] { "updater.exe", "--repository=https://github.com/Asken/IL2-SimpleRadioStandalone" }
                     })
            {
                var parsed = UpdaterArguments.Parse(args);

                Assert.AreEqual("Asken/IL2-SimpleRadioStandalone", parsed.Repository, string.Join(" ", args));
            }
        }

        [TestMethod]
        public void ParseIgnoresAnInvalidRepository()
        {
            var parsed = UpdaterArguments.Parse(new[] { "updater.exe", "-beta", "-repository", "../../evil", "-tag", "v1.0.6.0" });

            Assert.IsNull(parsed.Repository);
            Assert.IsTrue(parsed.Beta);
            Assert.AreEqual("v1.0.6.0", parsed.ReleaseTag);
        }

        [TestMethod]
        public void BuiltArgumentsParseBack()
        {
            var built = UpdaterArguments.Build(false, "client-v1.0.6.0-asken.1", "Asken/IL2-SimpleRadioStandalone");
            var parsed = UpdaterArguments.Parse(SplitLikeWindows("updater.exe " + built));

            Assert.IsFalse(parsed.Beta);
            Assert.AreEqual("client-v1.0.6.0-asken.1", parsed.ReleaseTag);
            Assert.AreEqual("Asken/IL2-SimpleRadioStandalone", parsed.Repository);
        }

        // Environment.GetCommandLineArgs() splits on spaces and drops the quotes the builder adds.
        private static string[] SplitLikeWindows(string commandLine)
        {
            return commandLine.Replace("\"", string.Empty).Split(' ');
        }
    }
}
