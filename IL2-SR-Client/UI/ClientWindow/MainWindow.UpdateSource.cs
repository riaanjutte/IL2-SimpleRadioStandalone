using System.Windows;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Localization;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Settings;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.UI
{
    /// <summary>
    /// The update source in the main window's settings: the GitHub repository the update check and the
    /// AutoUpdater use. Empty means the build's default (<see cref="ReleaseSource.Build"/>).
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
            if (problem != null)
            {
                UpdateSourceStatusText.Text = problem;
                return;
            }

            var stored = _globalSettings.GetClientSetting(GlobalSettingsKeys.UpdateRepository).RawValue;
            var source = ReleaseSource.Build.WithRepository(stored);
            var text = LocalizationManager.Format("Updates come from {0}.", source.RepositoryUrl);
            if (!source.IsSameRepository(ReleaseSource.Build))
            {
                // The AutoUpdater runs the installer it downloads from there: make a changed source obvious.
                text += " " + LocalizationManager.Format(
                    "This is not this build's default ({0}). Only use a repository you trust.",
                    ReleaseSource.Build.Repository);
            }

            UpdateSourceStatusText.Text = text;
        }
    }
}
