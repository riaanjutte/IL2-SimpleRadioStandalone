using System.Collections.Generic;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Network
{
    /// <summary>
    /// Where updates come from: the repository as a setting with the build's default, and a fork's builds
    /// ("client-v1.0.6.0-asken.1") ordered as stable releases of upstream's version.
    /// </summary>
    [TestClass]
    public class ReleaseSourceTests
    {
        private const string Fork = "Asken/IL2-SimpleRadioStandalone";

        [TestMethod]
        public void BuildWithoutPropertiesKeepsUpstream()
        {
            Assert.AreEqual(ReleaseSource.UpstreamRepository, ReleaseSource.Build.Repository);
            Assert.AreEqual("riaanjutte/IL2-SimpleRadioStandalone", ReleaseSource.Build.Repository);
            Assert.AreEqual(string.Empty, ReleaseSource.Build.BuildSuffix);
            Assert.AreEqual(ReleaseMetadata.ReleaseTag, ReleaseSource.Build.ReleaseTag);
            Assert.AreEqual(ReleaseMetadata.GithubUserAgent, ReleaseSource.Build.UserAgent);
        }

        [TestMethod]
        public void BuildValuesSetTheDefaults()
        {
            var source = ReleaseSource.FromValues(Fork, "asken.1");

            Assert.AreEqual("Asken", source.Owner);
            Assert.AreEqual("IL2-SimpleRadioStandalone", source.Name);
            Assert.AreEqual("asken.1", source.BuildSuffix);
            Assert.AreEqual(ReleaseMetadata.ReleaseTag + "-asken.1", source.ReleaseTag);
            Assert.AreEqual("https://github.com/" + Fork, source.RepositoryUrl);
        }

        [TestMethod]
        public void InvalidBuildValuesFallBackToUpstream()
        {
            var source = ReleaseSource.FromValues("not a repository", "Asken 1");

            Assert.AreEqual(ReleaseSource.UpstreamRepository, source.Repository);
            Assert.AreEqual(string.Empty, source.BuildSuffix);
        }

        [TestMethod]
        public void SettingChoosesAnotherRepositoryAndKeepsTheBuild()
        {
            var build = ReleaseSource.FromValues(Fork, "asken.1");

            var upstream = build.WithRepository(ReleaseSource.UpstreamRepository);

            Assert.AreEqual(ReleaseSource.UpstreamRepository, upstream.Repository);
            Assert.AreEqual("asken.1", upstream.BuildSuffix);
        }

        [TestMethod]
        public void EmptyOrInvalidSettingKeepsTheBuildDefault()
        {
            var build = ReleaseSource.FromValues(Fork, "asken.1");

            foreach (var value in new[] { null, "", "   ", "owner", "owner/", "/name", "a/b/c", "own er/name", "owner/na me",
                         "-owner/name", "owner-/name", "-/name", "owner/..", "owner/.", "https://evil.example/owner/name",
                         "owner/name\"", "owner/name;rm" })
            {
                Assert.AreEqual(Fork, build.WithRepository(value).Repository, "value: " + value);
            }
        }

        [TestMethod]
        public void RepositoryIsReadAsGitHubWritesIt()
        {
            var cases = new Dictionary<string, string>
            {
                { "Asken/IL2-SimpleRadioStandalone", Fork },
                { "  Asken/IL2-SimpleRadioStandalone  ", Fork },
                { "https://github.com/Asken/IL2-SimpleRadioStandalone", Fork },
                { "https://github.com/Asken/IL2-SimpleRadioStandalone/", Fork },
                { "github.com/Asken/IL2-SimpleRadioStandalone.git", Fork },
                { "some-org/repo.name_2", "some-org/repo.name_2" },
                // Older GitHub accounts have two hyphens in a row.
                { "own--er/name", "own--er/name" },
                { "a/b", "a/b" }
            };

            foreach (var pair in cases)
            {
                Assert.AreEqual(pair.Value, ReleaseSource.NormalizeRepository(pair.Key), "value: " + pair.Key);
            }
        }

        [TestMethod]
        public void ForkTagsWithAPrefixAreClientReleases()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.1");
            var releases = Releases(
                Stable("client-v1.0.6.0-asken.2"),
                WebServer("web-v1.0.6.0-asken.3"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, false);

            Assert.IsNotNull(selected);
            Assert.AreEqual("client-v1.0.6.0-asken.2", selected.TagName);
            Assert.AreEqual("1.0.6.0-asken.2", selected.DisplayVersion);
        }

        [TestMethod]
        public void OnlyTheClientPrefixMakesATagAClientRelease()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0");
            // A web server release that carries a client zip all the same: its tag keeps it out.
            var releases = Releases(Stable("web-v1.0.7.0"));

            Assert.IsNull(UpdateReleaseSelector.SelectClientUpdate(releases, current, false));
            Assert.IsNull(UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, current, false, null));
        }

        [TestMethod]
        public void StableSuffixThatIsNoBuildSuffixOrdersNothing()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0");
            var releases = Releases(Stable("1.0.6.0-hotfix"));

            Assert.IsNull(UpdateReleaseSelector.SelectClientUpdate(releases, current, false));
        }

        [TestMethod]
        public void BuildSuffixIsNotABeta()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.1");

            Assert.IsFalse(current.IsPrerelease);
            Assert.AreEqual("1.0.6.0-asken.1", current.TagName);
            Assert.IsFalse(UpdateReleaseSelector.ShouldAllowBetaDownloads(false, current, "1.0.6.0"));
        }

        [TestMethod]
        public void UpstreamBetaWithBuildSuffixStaysABeta()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.7.0", "1.0.7.0-beta.1", "asken.1");

            Assert.IsTrue(current.IsPrerelease);
            Assert.AreEqual("1.0.7.0-beta.1-asken.1", current.TagName);
        }

        [TestMethod]
        public void NewerBuildOfTheSameVersionIsAnUpdate()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.1");
            var releases = Releases(
                Stable("client-v1.0.6.0-asken.1"),
                Stable("client-v1.0.6.0-asken.10"),
                Stable("client-v1.0.6.0-asken.2"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, false);
            var download = UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, current, false, null);

            Assert.AreEqual("client-v1.0.6.0-asken.10", selected.TagName);
            Assert.AreEqual("client-v1.0.6.0-asken.10", download.TagName);
        }

        [TestMethod]
        public void SameOrOlderBuildIsNotAnUpdate()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.2");
            var releases = Releases(
                Stable("client-v1.0.6.0-asken.1"),
                Stable("client-v1.0.6.0-asken.2"),
                Stable("client-v1.0.5.1-asken.9"));

            Assert.IsNull(UpdateReleaseSelector.SelectClientUpdate(releases, current, false));
            Assert.IsNull(UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, current, false, null));
        }

        [TestMethod]
        public void StockInstallSeesTheForkBuildOfItsVersionAsNewer()
        {
            var stock = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0");
            var releases = Releases(Stable("client-v1.0.6.0-asken.1"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, stock, false);

            Assert.IsNotNull(selected);
            Assert.AreEqual("client-v1.0.6.0-asken.1", selected.TagName);
        }

        [TestMethod]
        public void ForkBuildMovesToANewerUpstreamVersion()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.3");
            var releases = Releases(
                Stable("client-v1.0.6.0-asken.3"),
                Stable("client-v1.0.6.1-asken.1"));

            Assert.AreEqual("client-v1.0.6.1-asken.1",
                UpdateReleaseSelector.SelectClientUpdate(releases, current, false).TagName);
        }

        [TestMethod]
        public void ForkBetaBuildsOrderByBetaThenBuild()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.7.0", "1.0.7.0-beta.1", "asken.1");
            var releases = Releases(
                Beta("client-v1.0.7.0-beta.1-asken.2"),
                Beta("client-v1.0.7.0-beta.2-asken.1"),
                Beta("client-v1.0.7.0-beta.1-asken.1"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, true);

            Assert.AreEqual("client-v1.0.7.0-beta.2-asken.1", selected.TagName);
        }

        [TestMethod]
        public void StableForkBuildIsNotOfferedAsBetaOnTheStableChannel()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.1");
            var releases = Releases(Beta("client-v1.0.7.0-beta.1-asken.1"));

            Assert.IsNull(UpdateReleaseSelector.SelectClientUpdate(releases, current, false));
        }

        [TestMethod]
        public void TargetTagWithPrefixIsFound()
        {
            var current = UpdateReleaseSelector.CreateCurrentReleaseInfo("1.0.6.0", "1.0.6.0", "asken.1");
            var releases = Releases(
                Stable("client-v1.0.6.0-asken.2"),
                Stable("client-v1.0.6.0-asken.3"));

            var download = UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, current, false, "client-v1.0.6.0-asken.2");

            Assert.AreEqual("client-v1.0.6.0-asken.2", download.TagName);
        }

        private static List<UpdateReleaseCandidate> Releases(params UpdateReleaseCandidate[] releases)
        {
            return new List<UpdateReleaseCandidate>(releases);
        }

        private static UpdateReleaseCandidate Stable(string tag)
        {
            return Release(tag, false, "IL2-SimpleRadioStandalone-");
        }

        private static UpdateReleaseCandidate Beta(string tag)
        {
            return Release(tag, true, "IL2-SimpleRadioStandalone-");
        }

        // A web server release of the fork: the same repository, but no client zip.
        private static UpdateReleaseCandidate WebServer(string tag)
        {
            return Release(tag, false, "IL2-SRS-Server-Web-");
        }

        private static UpdateReleaseCandidate Release(string tag, bool prerelease, string assetPrefix)
        {
            return new UpdateReleaseCandidate
            {
                TagName = tag,
                HtmlUrl = "https://github/releases/" + tag,
                IsDraft = false,
                IsPrerelease = prerelease,
                Assets = new List<UpdateReleaseAsset>
                {
                    new UpdateReleaseAsset
                    {
                        Name = assetPrefix + tag + ".zip",
                        BrowserDownloadUrl = "https://downloads/" + tag + ".zip"
                    }
                }
            };
        }
    }
}
