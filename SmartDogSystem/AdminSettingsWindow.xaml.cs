using System;
using System.Windows;

namespace SmartDogSystem
{
    public partial class AdminSettingsWindow : Window
    {
        private long _deviceId;

        public AdminSettingsWindow(long deviceId)
        {
            InitializeComponent();
            _deviceId = deviceId;
            Loaded += AdminSettingsWindow_Loaded;
        }

        private async void AdminSettingsWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var settings = await SupabaseService.GetAdminSettingsAsync(_deviceId);
            if (settings != null)
            {
                txtTempHot.Text = settings.TempHot.ToString("F1");
                txtTempCold.Text = settings.TempCold.ToString("F1");
                txtVibeMax.Text = settings.VibeMax.ToString("F1");
                txtPressMax.Text = settings.PressMax.ToString("F1");
            }
            else
            {
                MessageBox.Show("설정을 불러오는데 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void btnSave_Click(object sender, RoutedEventArgs e)
        {
            if (double.TryParse(txtTempHot.Text, out double hot) &&
                double.TryParse(txtTempCold.Text, out double cold) &&
                double.TryParse(txtVibeMax.Text, out double vibe) &&
                double.TryParse(txtPressMax.Text, out double press))
            {
                btnSave.IsEnabled = false;
                bool success = await SupabaseService.UpdateAdminSettingsAsync(_deviceId, hot, cold, vibe, press);
                if (success)
                {
                    MessageBox.Show("설정이 저장되었습니다.", "성공", MessageBoxButton.OK, MessageBoxImage.Information);
                    this.Close();
                }
                else
                {
                    MessageBox.Show("설정 저장에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    btnSave.IsEnabled = true;
                }
            }
            else
            {
                MessageBox.Show("모든 값을 올바른 숫자로 입력해주세요.", "입력 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
