namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Network
{
    public static class ReleaseMetadata
    {
        public const string GithubUsername = "riaanjutte";
        public const string GithubRepository = "IL2-SimpleRadioStandalone";
        public const string GithubUserAgent = GithubUsername + "_" + GithubRepository;

        public const string Version = "1.0.6.0";
        public const string ReleaseTag = "1.0.6.0-beta.2";
        public const string ProductVersion = ReleaseTag == "" ? Version : ReleaseTag;
        public const string MinimumProtocolVersion = "1.0.0.0";
    }
}
