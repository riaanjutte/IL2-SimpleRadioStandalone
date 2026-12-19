using System.Windows;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Localization;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Settings;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.UI
{
    /// <summary>
    /// The update source in Global Settings: the GitHub repository the update check and the AutoUpdater use.
    /// Empty means the build's default (<see cref="ReleaseSource.Build"/>).
    /// </summary>
    public partial class MainWindow
    {
        private void InitUpdateSource()
        {
            var stored = _globalSettings.GetClientSetting(GlobalSettingsKeys.UpdateRepository).RawValue;
            UpdateRepositoryBox.Text = ReleaseSource.Build.WithRepository(stored).Repository;
            UpdateUpdateSourceStatus(null);
        }

        private void UpdateRepositoryUseButton_Click(object sender, RoutedEventArgs e)
        {
            var repository = ReleaseSource.NormalizeRepository(UpdateRepositoryBox.Text);
            if (repository == null)
            {
                UpdateUpdateSourceStatus(LocalizationManager.Get("Write the repository as owner/name, as on GitHub."));
                return;
            }

            // The build's own default is stored as empty, so a later build with another default is followed.
            var isDefault = ReleaseSource.Build.IsSameRepository(ReleaseSource.Build.WithRepository(repository));
            _globalSettings.SetClientSetting(GlobalSettingsKeys.UpdateRepository, isDefault ? string.Empty : repository);
            UpdateRepositoryBox.Text = repository;
            UpdateUpdateSourceStatus(null);
        }

        private void UpdateRepositoryDefaultButton_Click(object sender, RoutedEventArgs e)
        {
            _globalSettings.SetClientSetting(GlobalSettingsKeys.UpdateRepository, string.Empty);
            UpdateRepositoryBox.Text = ReleaseSource.Build.Repository;
            UpdateUpdateSourceStatus(null);
        }

        /// <param name="problem">A message about what was typed, or null to describe the source in use.</param>
        private void UpdateUpdateSourceStatus(string problem)
        {
            var stored = _globalSettings.GetClientSetting(GlobalSettingsKeys.UpdateRepository).RawValue;
            var source = ReleaseSource.Build.WithRepository(stored);

            // The AutoUpdater runs the installer it downloads from the source as administrator: the warning
            // stays for as long as the source in use isn't the build's default, whatever was just typed.
            var changed = !source.IsSameRepository(ReleaseSource.Build);
            UpdateSourceWarningText.Text = changed
                ? LocalizationManager.Format(
                    "This is not this build's default ({0}). An update downloads an installer from there and runs it as administrator. Only use a repository you trust.",
                    ReleaseSource.Build.Repository)
                : string.Empty;
            UpdateSourceWarning.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;

            UpdateSourceStatusText.Text = problem ??
                                          LocalizationManager.Format("Updates come from {0}.", source.RepositoryUrl);
        }
    }
}
