using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Network
{
    public static class UpdateReleaseSelector
    {
        public static UpdateReleaseInfo SelectClientUpdate(
            IEnumerable<UpdateReleaseCandidate> releases,
            UpdateReleaseInfo currentRelease,
            bool checkForBetaUpdates)
        {
            var releaseInfos = CreateReleaseInfos(releases, true).ToList();
            var latestStableRelease = releaseInfos
                .Where(release => !release.IsPrerelease)
                .Aggregate((UpdateReleaseInfo)null, GetNewerRelease);
            var latestBetaRelease = releaseInfos
                .Where(release => release.IsPrerelease)
                .Aggregate((UpdateReleaseInfo)null, GetNewerRelease);

            if (checkForBetaUpdates &&
                latestBetaRelease != null &&
                IsBetaUpdateAvailable(latestBetaRelease, latestStableRelease, currentRelease))
            {
                return latestBetaRelease;
            }

            if (IsReleaseNewerThanCurrent(latestStableRelease, currentRelease))
            {
                return latestStableRelease;
            }

            return null;
        }

        public static UpdateReleaseInfo SelectAutoUpdaterDownload(
            IEnumerable<UpdateReleaseCandidate> releases,
            UpdateReleaseInfo currentRelease,
            bool allowBeta,
            string targetTag)
        {
            if (!string.IsNullOrWhiteSpace(targetTag))
            {
                var targetRelease = CreateReleaseInfos(releases, true)
                    .FirstOrDefault(release => TagsEqual(release.TagName, targetTag));
                if (targetRelease != null)
                {
                    return targetRelease;
                }
            }

            var includePrereleases = allowBeta || (currentRelease != null && currentRelease.IsPrerelease);
            var latestRelease = CreateReleaseInfos(releases, includePrereleases)
                .Where(release => includePrereleases || !release.IsPrerelease)
                .Aggregate((UpdateReleaseInfo)null, GetNewerRelease);

            return IsReleaseNewerThanCurrent(latestRelease, currentRelease)
                ? latestRelease
                : null;
        }

        public static bool ShouldAllowBetaDownloads(
            bool betaRequested,
            UpdateReleaseInfo currentRelease,
            string updaterReleaseTag)
        {
            return betaRequested ||
                   (currentRelease != null && currentRelease.IsPrerelease) ||
                   (!string.IsNullOrWhiteSpace(updaterReleaseTag) &&
                    updaterReleaseTag.IndexOf("-", StringComparison.Ordinal) >= 0);
        }

        // ProductVersion uses '+' to distinguish an optional fork build from a prerelease.
        public static UpdateReleaseInfo FromInstalledProductVersion(string product)
        {
            if (string.IsNullOrWhiteSpace(product)) return null;
            var parts = product.Split('+');
            if (!TryParseReleaseVersion(parts[0], out var version)) return null;
            var suffix = parts.Length == 2 && ReleaseSource.IsValidBuildSuffix(parts[1]) ? parts[1] : null;
            return CreateCurrentReleaseInfo(version.ToString(), parts[0], suffix);
        }

        public static UpdateReleaseInfo CreateCurrentReleaseInfo(string versionValue, string releaseTag)
        {
            return CreateCurrentReleaseInfo(versionValue, releaseTag, null);
        }

        /// <param name="releaseTag">Upstream's release tag of the build (<see cref="ReleaseMetadata.ReleaseTag"/>):
        /// a '-' in it makes the build a beta.</param>
        /// <param name="buildSuffix">A fork's build suffix, such as <c>asken.1</c> (<see cref="ReleaseSource.BuildSuffix"/>),
        /// or null. It orders the fork's builds of one version; it never makes a build a beta.</param>
        public static UpdateReleaseInfo CreateCurrentReleaseInfo(string versionValue, string releaseTag, string buildSuffix)
        {
            Version version;
            if (!TryParseReleaseVersion(releaseTag, out version))
            {
                version = Version.Parse(versionValue);
            }

            var isPrerelease = !string.IsNullOrWhiteSpace(releaseTag) &&
                               NormalizeTag(releaseTag).IndexOf("-", StringComparison.Ordinal) >= 0;
            var tagName = ReleaseSource.WithBuildSuffix(releaseTag, buildSuffix);

            return new UpdateReleaseInfo
            {
                TagName = tagName,
                Version = version,
                DisplayVersion = GetDisplayVersion(tagName, version),
                IsPrerelease = isPrerelease,
                PrereleasePart = isPrerelease ? GetSuffixPart(releaseTag) : null,
                BuildSuffix = string.IsNullOrWhiteSpace(buildSuffix) ? null : buildSuffix
            };
        }

        public static bool IsReleaseNewerThanCurrent(UpdateReleaseInfo candidate, UpdateReleaseInfo current)
        {
            if (candidate == null)
            {
                return false;
            }

            if (current == null)
            {
                return true;
            }

            return CompareReleaseOrder(candidate, current) > 0;
        }

        public static bool TryParseReleaseVersion(string tagName, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return false;
            }

            var normalized = NormalizeTag(tagName);
            if (Version.TryParse(normalized, out version))
            {
                return true;
            }

            var suffixIndex = normalized.IndexOfAny(new[] {'-', '+'});
            if (suffixIndex > 0)
            {
                normalized = normalized.Substring(0, suffixIndex);
            }

            return Version.TryParse(normalized, out version);
        }

        public static string GetDisplayVersion(string tagName, Version version)
        {
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return version.ToString();
            }

            return NormalizeTag(tagName);
        }

        private static IEnumerable<UpdateReleaseInfo> CreateReleaseInfos(
            IEnumerable<UpdateReleaseCandidate> releases,
            bool includePrereleases)
        {
            if (releases == null)
            {
                yield break;
            }

            foreach (var release in releases)
            {
                UpdateReleaseInfo releaseInfo;
                if (TryCreateReleaseInfo(release, includePrereleases, out releaseInfo))
                {
                    yield return releaseInfo;
                }
            }
        }

        private static bool TryCreateReleaseInfo(
            UpdateReleaseCandidate release,
            bool includePrereleases,
            out UpdateReleaseInfo releaseInfo)
        {
            releaseInfo = null;

            if (release == null ||
                release.IsDraft ||
                (release.IsPrerelease && !includePrereleases))
            {
                return false;
            }

            Version releaseVersion;
            if (!TryParseReleaseVersion(release.TagName, out releaseVersion))
            {
                return false;
            }

            var asset = release.Assets?.FirstOrDefault(IsReleaseZipAsset);
            if (asset == null)
            {
                return false;
            }

            string prereleasePart;
            string buildSuffix;
            SplitSuffix(release.TagName, release.IsPrerelease, out prereleasePart, out buildSuffix);

            releaseInfo = new UpdateReleaseInfo
            {
                TagName = release.TagName,
                HtmlUrl = release.HtmlUrl,
                AssetName = asset.Name,
                AssetDownloadUrl = asset.BrowserDownloadUrl,
                Version = releaseVersion,
                DisplayVersion = GetDisplayVersion(release.TagName, releaseVersion),
                IsPrerelease = release.IsPrerelease,
                PrereleasePart = prereleasePart,
                BuildSuffix = buildSuffix
            };
            return true;
        }

        private static UpdateReleaseInfo GetNewerRelease(UpdateReleaseInfo current, UpdateReleaseInfo candidate)
        {
            if (current == null || CompareReleaseOrder(candidate, current) > 0)
            {
                return candidate;
            }

            return current;
        }

        private static bool IsBetaUpdateAvailable(
            UpdateReleaseInfo betaRelease,
            UpdateReleaseInfo stableRelease,
            UpdateReleaseInfo currentRelease)
        {
            return IsReleaseNewerThanCurrent(betaRelease, currentRelease) &&
                   (stableRelease == null ||
                    betaRelease.Version > stableRelease.Version ||
                    !IsReleaseNewerThanCurrent(stableRelease, currentRelease));
        }

        private static int CompareReleaseOrder(UpdateReleaseInfo left, UpdateReleaseInfo right)
        {
            if (ReferenceEquals(left, right))
            {
                return 0;
            }

            if (left == null)
            {
                return -1;
            }

            if (right == null)
            {
                return 1;
            }

            var versionCompare = left.Version.CompareTo(right.Version);
            if (versionCompare != 0)
            {
                return versionCompare;
            }

            if (left.IsPrerelease != right.IsPrerelease)
            {
                return left.IsPrerelease ? -1 : 1;
            }

            if (left.IsPrerelease)
            {
                var prereleaseCompare = ComparePrereleaseParts(left.PrereleasePart, right.PrereleasePart);
                if (prereleaseCompare != 0)
                {
                    return prereleaseCompare;
                }
            }

            // A fork's builds of the same release: none is oldest, then by the build number.
            return CompareBuildSuffixes(left.BuildSuffix, right.BuildSuffix);
        }

        private static int ComparePrereleaseParts(string leftPrerelease, string rightPrerelease)
        {
            if (leftPrerelease == null && rightPrerelease == null)
            {
                return 0;
            }

            if (leftPrerelease == null)
            {
                return 1;
            }

            if (rightPrerelease == null)
            {
                return -1;
            }

            return CompareDottedParts(leftPrerelease, rightPrerelease);
        }

        private static int CompareBuildSuffixes(string leftBuild, string rightBuild)
        {
            if (leftBuild == null && rightBuild == null)
            {
                return 0;
            }

            if (leftBuild == null)
            {
                return -1;
            }

            if (rightBuild == null)
            {
                return 1;
            }

            return CompareDottedParts(leftBuild, rightBuild);
        }

        private static int CompareDottedParts(string left, string right)
        {
            var leftParts = left.Split('.');
            var rightParts = right.Split('.');
            var length = Math.Max(leftParts.Length, rightParts.Length);

            for (var i = 0; i < length; i++)
            {
                if (i >= leftParts.Length)
                {
                    return -1;
                }

                if (i >= rightParts.Length)
                {
                    return 1;
                }

                int leftNumber;
                int rightNumber;
                var leftIsNumber = int.TryParse(leftParts[i], out leftNumber);
                var rightIsNumber = int.TryParse(rightParts[i], out rightNumber);

                if (leftIsNumber && rightIsNumber)
                {
                    var numericCompare = leftNumber.CompareTo(rightNumber);
                    if (numericCompare != 0)
                    {
                        return numericCompare;
                    }

                    continue;
                }

                if (leftIsNumber != rightIsNumber)
                {
                    return leftIsNumber ? -1 : 1;
                }

                var textCompare = string.CompareOrdinal(leftParts[i], rightParts[i]);
                if (textCompare != 0)
                {
                    return textCompare;
                }
            }

            return 0;
        }

        private static bool IsReleaseZipAsset(UpdateReleaseAsset asset)
        {
            return asset != null &&
                   !string.IsNullOrWhiteSpace(asset.Name) &&
                   !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl) &&
                   asset.Name.StartsWith("IL2-SimpleRadioStandalone", StringComparison.OrdinalIgnoreCase) &&
                   asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TagsEqual(string left, string right)
        {
            return string.Equals(NormalizeTag(left), NormalizeTag(right), StringComparison.OrdinalIgnoreCase);
        }

        // The client's tag prefix before the version: "client-v1.0.6.0". Another prefix, such as "web-v1.0.6.0",
        // is not a client version, so a web server release is skipped by its tag as well as by its assets.
        private static readonly Regex TagPrefix = new Regex(@"^client-(?=[vV]?[0-9])",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static string NormalizeTag(string tagName)
        {
            var tag = (tagName ?? string.Empty).Trim();
            return TagPrefix.Replace(tag, string.Empty).TrimStart('v', 'V');
        }

        /// <summary>Everything after the version's first '-' (up to a '+'), or null.</summary>
        private static string GetSuffixPart(string tagName)
        {
            var normalized = NormalizeTag(tagName);
            var suffixIndex = normalized.IndexOf('-');
            if (suffixIndex < 0 || suffixIndex + 1 >= normalized.Length)
            {
                return null;
            }

            var buildIndex = normalized.IndexOf('+', suffixIndex + 1);
            return buildIndex > suffixIndex
                ? normalized.Substring(suffixIndex + 1, buildIndex - suffixIndex - 1)
                : normalized.Substring(suffixIndex + 1);
        }

        // A fork's build suffix: a word and a number, the last '-' part of a tag ("1.0.7.0-beta.1-asken.1").
        private static readonly Regex BuildSuffixPart = new Regex(@"^[A-Za-z][A-Za-z0-9]*\.[0-9]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Splits a release tag's suffix into upstream's prerelease part and a fork's build suffix. GitHub's
        /// prerelease flag says which kind a release is: a stable release's whole suffix is a build suffix
        /// ("1.0.6.0-asken.1"); a beta's last part is one only after a prerelease part ("1.0.7.0-beta.1-asken.1").
        /// A suffix that isn't a word and a number ("1.0.6.0-hotfix") is no build suffix: it orders nothing.
        /// </summary>
        private static void SplitSuffix(string tagName, bool isPrerelease, out string prereleasePart, out string buildSuffix)
        {
            prereleasePart = null;
            buildSuffix = null;

            var suffix = GetSuffixPart(tagName);
            if (suffix == null)
            {
                return;
            }

            if (!isPrerelease)
            {
                if (BuildSuffixPart.IsMatch(suffix))
                {
                    buildSuffix = suffix;
                }

                return;
            }

            var lastDash = suffix.LastIndexOf('-');
            if (lastDash > 0 && BuildSuffixPart.IsMatch(suffix.Substring(lastDash + 1)))
            {
                prereleasePart = suffix.Substring(0, lastDash);
                buildSuffix = suffix.Substring(lastDash + 1);
                return;
            }

            prereleasePart = suffix;
        }
    }

    public class UpdateReleaseCandidate
    {
        public string TagName { get; set; }
        public string HtmlUrl { get; set; }
        public bool IsDraft { get; set; }
        public bool IsPrerelease { get; set; }
        public List<UpdateReleaseAsset> Assets { get; set; } = new List<UpdateReleaseAsset>();
    }

    public class UpdateReleaseAsset
    {
        public string Name { get; set; }
        public string BrowserDownloadUrl { get; set; }
    }

    public class UpdateReleaseInfo
    {
        public string TagName { get; set; }
        public string HtmlUrl { get; set; }
        public string AssetName { get; set; }
        public string AssetDownloadUrl { get; set; }
        public Version Version { get; set; }
        public string DisplayVersion { get; set; }
        public bool IsPrerelease { get; set; }

        /// <summary>Upstream's prerelease part of a beta ("beta.1"), or null.</summary>
        public string PrereleasePart { get; set; }

        /// <summary>A fork's build suffix ("asken.1"), or null.</summary>
        public string BuildSuffix { get; set; }
    }
}
