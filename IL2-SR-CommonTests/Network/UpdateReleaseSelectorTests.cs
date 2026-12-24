using System;
using System.Collections.Generic;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Network
{
    [TestClass]
    public class UpdateReleaseSelectorTests
    {
        [TestMethod]
        public void InstalledBetaIsNotAssumedToMatchTheStandaloneUpdater()
        {
            var releases = Releases(Stable("v1.0.5.1"), Beta("v1.0.6.0-beta.1"), Beta("v1.0.6.0-beta.2"));
            var previous = UpdateReleaseSelector.FromInstalledProductVersion("1.0.6.0-beta.1");
            var current = UpdateReleaseSelector.FromInstalledProductVersion("1.0.6.0-beta.2");
            var stable = UpdateReleaseSelector.FromInstalledProductVersion("1.0.6.0");
            Assert.AreEqual("v1.0.6.0-beta.2",
                UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, previous, true, null).TagName);
            Assert.IsNull(UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, current, true, null));
            Assert.IsNull(UpdateReleaseSelector.SelectAutoUpdaterDownload(releases, stable, true, null));
            Assert.IsFalse(UpdateReleaseSelector.FromInstalledProductVersion("1.0.6.0+asken.1").IsPrerelease);
            Assert.AreEqual("asken.2", UpdateReleaseSelector.FromInstalledProductVersion("1.0.6.0-beta.2+asken.2").BuildSuffix);
        }

        [TestMethod]
        public void StableClientWithBetaDisabledIgnoresPrereleases()
        {
            var current = Current("1.0.4.3", "1.0.4.3");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, false);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void StableClientWithEmptyReleaseTagDoesNotRedownloadSameVersion()
        {
            var current = Current(ReleaseMetadata.Version, "");
            var releases = Releases(Stable("v" + ReleaseMetadata.Version));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, false);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void CurrentReleaseMetadataDoesNotRedownloadMatchingRelease()
        {
            var current = Current(ReleaseMetadata.Version, ReleaseMetadata.ReleaseTag);
            var isPrerelease = !string.IsNullOrWhiteSpace(ReleaseMetadata.ReleaseTag);
            var tag = "v" + (isPrerelease ? ReleaseMetadata.ReleaseTag : ReleaseMetadata.Version);
            var releases = Releases(Release(tag, isPrerelease));

            var clientUpdate = UpdateReleaseSelector.SelectClientUpdate(
                releases,
                current,
                isPrerelease);
            var updaterDownload = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                isPrerelease,
                null);

            Assert.IsNull(clientUpdate);
            Assert.IsNull(updaterDownload);
        }

        [TestMethod]
        public void StableClientWithBetaEnabledDetectsLatestBeta()
        {
            var current = Current("1.0.4.3", "1.0.4.3");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, true);

            Assert.AreEqual("v1.0.4.5-beta.2", selected.TagName);
            Assert.IsTrue(selected.IsPrerelease);
        }

        [TestMethod]
        public void BetaClientDetectsNewerBeta()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.1");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, true);

            Assert.AreEqual("v1.0.4.5-beta.2", selected.TagName);
        }

        [TestMethod]
        public void LatestBetaClientHasNoUpdate()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.2");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, true);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void StableReleaseWithSameVersionSupersedesBeta()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.2");
            var releases = Releases(
                Stable("v1.0.4.5"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectClientUpdate(releases, current, true);

            Assert.AreEqual("v1.0.4.5", selected.TagName);
            Assert.IsFalse(selected.IsPrerelease);
        }

        [TestMethod]
        public void ExactTagDownloadSelectsRequestedRelease()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.1");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                false,
                "v1.0.4.5-beta.2");

            Assert.AreEqual("v1.0.4.5-beta.2", selected.TagName);
            Assert.AreEqual("https://downloads/1.0.4.5-beta.2.zip", selected.AssetDownloadUrl);
        }

        [TestMethod]
        public void DirectStableUpdaterDownloadsLatestStableOnly()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                false,
                null);

            Assert.AreEqual("v1.0.4.3", selected.TagName);
            Assert.IsFalse(selected.IsPrerelease);
        }

        [TestMethod]
        public void DirectStableUpdaterWithEmptyReleaseTagDoesNotRedownloadSameVersion()
        {
            var current = Current(ReleaseMetadata.Version, "");
            var releases = Releases(Stable("v" + ReleaseMetadata.Version));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                false,
                null);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void DirectStableUpdaterWithUnknownLocalInstallDownloadsLatestStable()
        {
            var releases = Releases(
                Stable("v1.0.4.5"),
                Beta("v1.0.4.6-beta.1"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                null,
                false,
                null);

            Assert.AreEqual("v1.0.4.5", selected.TagName);
            Assert.IsFalse(selected.IsPrerelease);
        }

        [TestMethod]
        public void BetaReleaseUpdaterAllowsStableClientToUpgradeToBeta()
        {
            var current = Current("1.0.4.7", "1.0.4.7");
            var allowBeta = UpdateReleaseSelector.ShouldAllowBetaDownloads(
                false,
                current,
                "1.0.4.8-beta.1");
            var releases = Releases(
                Stable("v1.0.4.7"),
                Beta("v1.0.4.8-beta.1"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                allowBeta,
                null);

            Assert.IsTrue(allowBeta);
            Assert.AreEqual("v1.0.4.8-beta.1", selected.TagName);
        }

        [TestMethod]
        public void StableReleaseUpdaterDoesNotEnableBetaChannel()
        {
            var current = Current("1.0.4.7", "1.0.4.7");

            var allowBeta = UpdateReleaseSelector.ShouldAllowBetaDownloads(
                false,
                current,
                "1.0.4.7");

            Assert.IsFalse(allowBeta);
        }

        [TestMethod]
        public void DirectBetaUpdaterDownloadsLatestBeta()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.1");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                false,
                null);

            Assert.AreEqual("v1.0.4.5-beta.2", selected.TagName);
        }

        [TestMethod]
        public void DirectLatestBetaUpdaterHasNoUpdate()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.2");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"),
                Beta("v1.0.4.5-beta.2"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                false,
                null);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void InvalidExactTagFallsBackSafely()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var releases = Releases(
                Stable("v1.0.4.3"),
                Beta("v1.0.4.5-beta.1"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                false,
                "v9.9.9.9-missing");

            Assert.AreEqual("v1.0.4.3", selected.TagName);
        }

        [TestMethod]
        public void NumericPrereleaseIdentifiersAreComparedNumerically()
        {
            var current = Current("1.0.4.5", "1.0.4.5-beta.2");
            var releases = Releases(
                Beta("v1.0.4.5-beta.2"),
                Beta("v1.0.4.5-beta.10"));

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releases,
                current,
                true,
                null);

            Assert.AreEqual("v1.0.4.5-beta.10", selected.TagName);
        }

        [TestMethod]
        public void ReleasesWithoutZipAssetAreIgnored()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var release = Stable("v1.0.4.3");
            release.Assets.Clear();

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                Releases(release),
                current,
                false,
                null);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void ReleaseSelectionIgnoresStandaloneAutoUpdaterExeAsset()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var release = Stable("v1.0.4.3");
            release.Assets.Clear();
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SRS-AutoUpdater.exe",
                BrowserDownloadUrl = "https://downloads/IL2-SRS-AutoUpdater.exe"
            });
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SimpleRadioStandalone-1.0.4.3.zip",
                BrowserDownloadUrl = "https://downloads/IL2-SimpleRadioStandalone-1.0.4.3.zip"
            });

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                Releases(release),
                current,
                false,
                null);

            Assert.AreEqual("IL2-SimpleRadioStandalone-1.0.4.3.zip", selected.AssetName);
            Assert.AreEqual("https://downloads/IL2-SimpleRadioStandalone-1.0.4.3.zip", selected.AssetDownloadUrl);
        }

        [TestMethod]
        public void ReleaseSelectionChoosesMainZipWhenMultipleAssetsExist()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var release = Stable("v1.0.4.3");
            release.Assets.Clear();
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SimpleRadioStandalone-1.0.4.3.txt",
                BrowserDownloadUrl = "https://downloads/readme.txt"
            });
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SRS-AutoUpdater.exe",
                BrowserDownloadUrl = "https://downloads/IL2-SRS-AutoUpdater.exe"
            });
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SimpleRadioStandalone-1.0.4.3.zip",
                BrowserDownloadUrl = "https://downloads/main.zip"
            });

            var selected = UpdateReleaseSelector.SelectClientUpdate(
                Releases(release),
                current,
                false);

            Assert.AreEqual("IL2-SimpleRadioStandalone-1.0.4.3.zip", selected.AssetName);
            Assert.AreEqual("https://downloads/main.zip", selected.AssetDownloadUrl);
        }

        [TestMethod]
        public void ReleaseSelectionIgnoresAssetWithMissingDownloadUrl()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var release = Stable("v1.0.4.3");
            release.Assets.Clear();
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SimpleRadioStandalone-1.0.4.3.zip",
                BrowserDownloadUrl = null
            });
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SRS-AutoUpdater.exe",
                BrowserDownloadUrl = "https://downloads/IL2-SRS-AutoUpdater.exe"
            });

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                Releases(release),
                current,
                false,
                null);

            Assert.IsNull(selected);
        }

        [TestMethod]
        public void ReleaseSelectionSkipsInvalidAssetAndUsesNextValidMainZip()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var release = Stable("v1.0.4.3");
            release.Assets.Clear();
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SimpleRadioStandalone-1.0.4.3.zip",
                BrowserDownloadUrl = " "
            });
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "IL2-SimpleRadioStandalone-1.0.4.3.zip",
                BrowserDownloadUrl = "https://downloads/valid.zip"
            });

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                Releases(release),
                current,
                false,
                null);

            Assert.AreEqual("https://downloads/valid.zip", selected.AssetDownloadUrl);
        }

        [TestMethod]
        public void ReleaseSelectionMatchesZipAssetNameCaseInsensitively()
        {
            var current = Current("1.0.4.2", "1.0.4.2");
            var release = Stable("v1.0.4.3");
            release.Assets.Clear();
            release.Assets.Add(new UpdateReleaseAsset
            {
                Name = "il2-simpleradiostandalone-1.0.4.3.ZIP",
                BrowserDownloadUrl = "https://downloads/case-insensitive.zip"
            });

            var selected = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                Releases(release),
                current,
                false,
                null);

            Assert.AreEqual("https://downloads/case-insensitive.zip", selected.AssetDownloadUrl);
        }

        private static UpdateReleaseInfo Current(string version, string tag)
        {
            return UpdateReleaseSelector.CreateCurrentReleaseInfo(version, tag);
        }

        private static List<UpdateReleaseCandidate> Releases(params UpdateReleaseCandidate[] releases)
        {
            return new List<UpdateReleaseCandidate>(releases);
        }

        private static UpdateReleaseCandidate Stable(string tag)
        {
            return Release(tag, false);
        }

        private static UpdateReleaseCandidate Beta(string tag)
        {
            return Release(tag, true);
        }

        private static UpdateReleaseCandidate Release(string tag, bool prerelease)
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
                        Name = "IL2-SimpleRadioStandalone-" + tag.TrimStart('v') + ".zip",
                        BrowserDownloadUrl = "https://downloads/" + tag.TrimStart('v') + ".zip"
                    }
                }
            };
        }
    }
}
