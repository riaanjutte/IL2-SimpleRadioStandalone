using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Microsoft.Win32;
using Octokit;
using MessageBox = System.Windows.MessageBox;
using Path = System.IO.Path;

namespace AutoUpdater
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private const string InstallRegistryPath = "HKEY_CURRENT_USER\\SOFTWARE\\IL2-SRS";
        private const string InstallRegistryValue = "SRSPath";
        private Uri _uri;
        private string _directory;
        private string _file;
        private bool _cancel = false;
        private DispatcherTimer _progressCheckTimer;
        private double _lastValue = -1;

        private string changelogURL = "";

        public MainWindow()
        {
            InitializeComponent();
            if (!ConfirmUpdateSource())
            {
                Environment.Exit(0);

                return;
            }

            QuitSimpleRadio();
            if (IsAnotherRunning())
            {
                MessageBox.Show("Please close IL2-SimpleRadio Standalone before running", "SRS Auto Updater",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Environment.Exit(0);

                return;
            }

            try
            {
                DownloadLatestVersion();
            }
            catch (Exception ex)
            {
                ShowError();
            }
            
        }

        /// <summary>
        /// Asks before updating from a repository that isn't the build's default. The installer the updater
        /// downloads runs as administrator, and the repository comes from a setting any program can change, so the
        /// question is asked here, in the updater itself, where a changed setting can't skip it.
        /// </summary>
        private static bool ConfirmUpdateSource()
        {
            var source = ReleaseSource.Build.WithRepository(
                UpdaterArguments.Parse(Environment.GetCommandLineArgs()).Repository);
            if (source.IsSameRepository(ReleaseSource.Build))
            {
                return true;
            }

            var answer = MessageBox.Show(
                "This update comes from github.com/" + source.Repository + ", which is not this build's default " +
                "(github.com/" + ReleaseSource.Build.Repository + ").\n\n" +
                "The updater downloads an installer from there and runs it as administrator. " +
                "Only continue if you trust that repository.\n\n" +
                "Download and install from github.com/" + source.Repository + "?",
                "SRS Auto Updater",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            return answer == MessageBoxResult.Yes;
        }

        private void QuitSimpleRadio()
        {
            foreach (var clsProcess in Process.GetProcesses())
            {
                if (clsProcess.ProcessName.ToLower().Trim().StartsWith("il2-sr-"))
                {
                    clsProcess.Kill();
                    clsProcess.WaitForExit(5000);
                    clsProcess.Dispose();
                }
            }
        }

        private bool IsAnotherRunning()
        {
            Process currentProcess = Process.GetCurrentProcess();
            string currentProcessName = currentProcess.ProcessName.ToLower().Trim();

            foreach (Process clsProcess in Process.GetProcesses())
            {
                if (clsProcess.Id != currentProcess.Id &&
                    clsProcess.ProcessName.ToLower().Trim() == currentProcessName)
                {
                    return true;
                }
            }

            return false;
        }

        private async Task<Uri> GetPathToLatestVersion()
        {
            var updaterArguments = UpdaterArguments.Parse(Environment.GetCommandLineArgs());
            // The client passes the repository its settings name; started on its own, the build's default.
            var source = ReleaseSource.Build.WithRepository(updaterArguments.Repository);

            Status.Content = "Finding Latest IL2-SRS Version on github.com/" + source.Repository;
            var githubClient = new GitHubClient(new ProductHeaderValue(source.UserAgent, ReleaseMetadata.Version));

            var targetTag = updaterArguments.ReleaseTag;
            var localRelease = GetLocalInstalledReleaseInfo();
            bool allowBeta = UpdateReleaseSelector.ShouldAllowBetaDownloads(
                updaterArguments.Beta,
                localRelease,
                ReleaseMetadata.ReleaseTag);

            var releases = await githubClient.Repository.Release.GetAll(source.Owner, source.Name);
            var releaseCandidates = releases.Select(ToUpdateReleaseCandidate).ToList();
            var latestRelease = UpdateReleaseSelector.SelectAutoUpdaterDownload(
                releaseCandidates,
                localRelease,
                allowBeta,
                targetTag);

            if (latestRelease == null)
            {
                return null;
            }
            
            changelogURL = latestRelease.HtmlUrl;
            Status.Content = (latestRelease.IsPrerelease ? "Downloading Beta Version " : "Downloading Version ") + latestRelease.DisplayVersion +
                             " from github.com/" + source.Repository;
            return new Uri(latestRelease.AssetDownloadUrl);
        }

        private static UpdateReleaseInfo GetLocalInstalledReleaseInfo()
        {
            foreach (var clientPath in GetPossibleInstalledClientPaths())
            {
                var installed = ReadInstalledClient(clientPath);
                if (installed != null) return installed;
            }

            return null;
        }

        private static IEnumerable<string> GetPossibleInstalledClientPaths()
        {
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            yield return Path.Combine(baseDirectory, "IL2-SR-ClientRadio.exe");

            var registryInstallPath = ReadInstalledPath();
            if (!string.IsNullOrWhiteSpace(registryInstallPath))
            {
                yield return Path.Combine(registryInstallPath, "IL2-SR-ClientRadio.exe");
            }
        }

        private static string ReadInstalledPath()
        {
            try
            {
                return Registry.GetValue(InstallRegistryPath, InstallRegistryValue, "") as string;
            }
            catch
            {
                return "";
            }
        }

        private static UpdateReleaseInfo ReadInstalledClient(string filePath)
        {
            if (!File.Exists(filePath)) return null;
            var product = FileVersionInfo.GetVersionInfo(filePath).ProductVersion;
            // Beta 1 shipped without its beta suffix. Match only the published client, never a
            // later stable build or a fork sharing its numeric file version.
            if (product == "1.0.6.0")
            {
                using (var stream = File.OpenRead(filePath))
                using (var sha = SHA256.Create())
                {
                    var digest = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                    if (digest == "8E6B6E30098E40F0D90309360B607C5EF4733B8C83AB9875AC883BEA2C1BAE26")
                        product = "1.0.6.0-beta.1";
                }
            }
            return UpdateReleaseSelector.FromInstalledProductVersion(product);
        }

        public void ShowNoUpdateAvailable()
        {
            MessageBox.Show("No newer IL2-SRS update is available.",
                "SRS Auto Updater",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            Close();
        }

        public void ShowError()
        {
            MessageBox.Show("Error Auto Updating IL2-SRS - Please check internet connection and try again \n\nAlternatively: \n1. Download the latest IL2-SimpleRadioStandalone.zip from the SRS Github Release page\n2. Extract all the files to a temporary directory\n3. Run the installer.",
                "Auto Updater Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Close();
        }

        public async void DownloadLatestVersion()
        {
            try
            {
                _uri = await GetPathToLatestVersion();
                if (_uri == null)
                {
                    ShowNoUpdateAvailable();
                    return;
                }

                _directory = GetTemporaryDirectory();
                _file = _directory + "\\temp.zip";

                using (WebClient wc = new MyWebClient())
                {

                    wc.Headers.Add("user-agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko)");
                    wc.DownloadProgressChanged += DownloadProgressChanged;
                    wc.DownloadFileAsync(_uri, _file);
                    wc.DownloadFileCompleted += DownloadComplete;

                    //check download progress periodically - if the download is stalled we dont get told by anything
                    _progressCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                    _progressCheckTimer.Tick += CheckProgress;
                    _progressCheckTimer.Start();

                }
            }
            catch (Exception ex)
            {
               ShowError();
            }
        }

        private void CheckProgress(object sender, EventArgs e)
        {
            if (_lastValue == DownloadProgress.Value)
            {
                //no progress
                ShowError();
            }

            _lastValue = DownloadProgress.Value;


        }

        private void DownloadComplete(object sender, AsyncCompletedEventArgs e)
        {
            if (!_cancel)
            {
                ZipFile.ExtractToDirectory(_file, Path.Combine(_directory, "extract"));

                Thread.Sleep(400);

                ProcessStartInfo procInfo = new ProcessStartInfo();
                procInfo.WorkingDirectory = Path.Combine(_directory, "extract"); 
                procInfo.Arguments = "-autoupdate";
                procInfo.FileName = Path.Combine(Path.Combine(_directory, "extract"), "installer.exe");
                procInfo.UseShellExecute = false;
                Process.Start(procInfo);
            } 
            
            Close();
        }

        public string GetTemporaryDirectory()
        {
            string tempFolder = Path.GetTempFileName();
            File.Delete(tempFolder);
            Directory.CreateDirectory(tempFolder);

            return tempFolder;
        }

        private void DownloadProgressChanged(object sender, DownloadProgressChangedEventArgs e)
        {
            DownloadProgress.Value = e.ProgressPercentage;
        }

        private void CancelButtonClick(object sender, RoutedEventArgs e)
        {
            _cancel = true;
            Close();
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            _cancel = true;
            _progressCheckTimer?.Stop();
        }

        private static UpdateReleaseCandidate ToUpdateReleaseCandidate(Release release)
        {
            return new UpdateReleaseCandidate
            {
                TagName = release.TagName,
                HtmlUrl = release.HtmlUrl,
                IsDraft = release.Draft,
                IsPrerelease = release.Prerelease,
                Assets = release.Assets
                    .Select(asset => new UpdateReleaseAsset
                    {
                        Name = asset.Name,
                        BrowserDownloadUrl = asset.BrowserDownloadUrl
                    })
                    .ToList()
            };
        }
    }
}
