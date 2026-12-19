using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Network
{
    /// <summary>
    /// Where updates come from: the GitHub repository the client and the AutoUpdater ask for releases, and the
    /// build's own suffix (a fork's build number, such as <c>asken.1</c>).
    /// <para>
    /// The defaults are upstream's. A fork's release changes them at build time, without code changes:
    /// <c>msbuild /p:SrsUpdateRepository=owner/name /p:SrsBuildSuffix=name.1</c> writes them into the
    /// IL2-SR-Common assembly as <see cref="AssemblyMetadataAttribute"/>s (see IL2-SR-Common.csproj). A player can
    /// still choose another repository in the client's settings.
    /// </para>
    /// </summary>
    public sealed class ReleaseSource
    {
        public const string UpstreamRepository = ReleaseMetadata.GithubUsername + "/" + ReleaseMetadata.GithubRepository;

        public const string RepositoryMetadataKey = "SrsUpdateRepository";
        public const string BuildSuffixMetadataKey = "SrsBuildSuffix";

        // GitHub's own rules: an owner is letters, digits and hyphens, not at either end (older accounts have
        // two hyphens in a row); a repository adds '.' and '_'.
        private static readonly Regex RepositoryPattern = new Regex(
            @"^(?<owner>[A-Za-z0-9](?:[A-Za-z0-9-]{0,37}[A-Za-z0-9])?)/(?<name>[A-Za-z0-9._-]{1,100})$",
            RegexOptions.CultureInvariant);

        // A build suffix is a lower-case word and a number: "asken.1".
        private static readonly Regex BuildSuffixPattern = new Regex(@"^[a-z][a-z0-9]{0,19}\.[0-9]{1,6}$",
            RegexOptions.CultureInvariant);

        /// <summary>Upstream's repository and no build suffix: what every build used before this was a setting.</summary>
        public static ReleaseSource Upstream { get; } = new ReleaseSource(
            ReleaseMetadata.GithubUsername, ReleaseMetadata.GithubRepository, string.Empty);

        /// <summary>This build's defaults, as built (upstream's unless the build set its own).</summary>
        public static ReleaseSource Build { get; } = FromAssembly(typeof(ReleaseSource).Assembly);

        public string Owner { get; }
        public string Name { get; }

        /// <summary>The build's suffix, such as <c>asken.1</c>, or empty.</summary>
        public string BuildSuffix { get; }

        /// <summary><c>owner/name</c>.</summary>
        public string Repository => Owner + "/" + Name;

        public string RepositoryUrl => "https://github.com/" + Repository;

        /// <summary>For GitHub's User-Agent header, which every API request needs.</summary>
        public string UserAgent => Owner + "_" + Name;

        /// <summary>This build's release tag: upstream's <see cref="ReleaseMetadata.ReleaseTag"/> and the build suffix.</summary>
        public string ReleaseTag => WithBuildSuffix(ReleaseMetadata.ReleaseTag, BuildSuffix);

        private ReleaseSource(string owner, string name, string buildSuffix)
        {
            Owner = owner;
            Name = name;
            BuildSuffix = buildSuffix ?? string.Empty;
        }

        /// <summary>The same build, updating from another repository. An empty or invalid value keeps this one.</summary>
        public ReleaseSource WithRepository(string repository)
        {
            string owner;
            string name;
            if (!TryParseRepository(repository, out owner, out name))
            {
                return this;
            }

            return new ReleaseSource(owner, name, BuildSuffix);
        }

        public bool IsSameRepository(ReleaseSource other)
        {
            return other != null && string.Equals(Repository, other.Repository, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Reads <c>owner/name</c> as GitHub writes it, also from a pasted <c>https://github.com/owner/name</c> link.
        /// </summary>
        public static bool TryParseRepository(string value, out string owner, out string name)
        {
            owner = null;
            name = null;

            var text = (value ?? string.Empty).Trim();
            foreach (var prefix in new[] { "https://github.com/", "http://github.com/", "github.com/" })
            {
                if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    text = text.Substring(prefix.Length);
                    break;
                }
            }

            text = text.TrimEnd('/');
            if (text.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(0, text.Length - 4);
            }

            var match = RepositoryPattern.Match(text);
            if (!match.Success)
            {
                return false;
            }

            var repositoryName = match.Groups["name"].Value;
            if (repositoryName == "." || repositoryName == "..")
            {
                return false;
            }

            owner = match.Groups["owner"].Value;
            name = repositoryName;
            return true;
        }

        /// <summary>The value written the way it is stored, or null when it isn't a repository.</summary>
        public static string NormalizeRepository(string value)
        {
            string owner;
            string name;
            return TryParseRepository(value, out owner, out name) ? owner + "/" + name : null;
        }

        public static bool IsValidBuildSuffix(string value)
        {
            return !string.IsNullOrEmpty(value) && BuildSuffixPattern.IsMatch(value);
        }

        public static string WithBuildSuffix(string releaseTag, string buildSuffix)
        {
            if (string.IsNullOrWhiteSpace(buildSuffix))
            {
                return releaseTag;
            }

            var tag = string.IsNullOrWhiteSpace(releaseTag) ? ReleaseMetadata.Version : releaseTag.Trim();
            return tag + "-" + buildSuffix;
        }

        /// <summary>
        /// The defaults an assembly was built with. Values that are missing or not valid fall back to upstream's,
        /// so a build without them (or a project compiling these sources in) behaves as before.
        /// </summary>
        public static ReleaseSource FromAssembly(Assembly assembly)
        {
            var metadata = assembly == null
                ? new AssemblyMetadataAttribute[0]
                : assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false)
                    .OfType<AssemblyMetadataAttribute>()
                    .ToArray();

            return FromValues(
                metadata.FirstOrDefault(m => m.Key == RepositoryMetadataKey)?.Value,
                metadata.FirstOrDefault(m => m.Key == BuildSuffixMetadataKey)?.Value);
        }

        public static ReleaseSource FromValues(string repository, string buildSuffix)
        {
            string owner;
            string name;
            if (!TryParseRepository(repository, out owner, out name))
            {
                owner = ReleaseMetadata.GithubUsername;
                name = ReleaseMetadata.GithubRepository;
            }

            return new ReleaseSource(owner, name, IsValidBuildSuffix(buildSuffix) ? buildSuffix : string.Empty);
        }
    }
}
