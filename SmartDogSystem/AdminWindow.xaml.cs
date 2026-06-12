using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace SmartDogSystem
{
    public partial class AdminWindow : Window
    {
        private UserProfile _profile;

        public AdminWindow(UserProfile adminProfile)
        {
            InitializeComponent();
            _profile = adminProfile;

            txtUserInfo.Text = $"{_profile.Name} 관리자님";

            LoadPendingAdmins();
            LoadEventLogs();
        }

        private async void LoadPendingAdmins()
        {
            try
            {
                var list = await SupabaseService.GetPendingAdminsAsync();
                dgPendingUsers.ItemsSource = list;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"승인 대기열 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void LoadEventLogs()
        {
            try
            {
                var logs = await SupabaseService.GetEventLogsAsync();
                if (logs != null)
                {
                    dgEventLogs.ItemsSource = logs;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이벤트 로그 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void btnApprove_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                var user = button.DataContext as UserProfile;
                if (user != null)
                {
                    var result = MessageBox.Show($"'{user.Name}'님의 관리자 가입 요청을 승인하시겠습니까?", "어드민 승인", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (result == MessageBoxResult.Yes)
                    {
                        bool success = await SupabaseService.UpdateUserRoleAsync(user.Id, "관리자");
                        if (success)
                        {
                            MessageBox.Show("어드민 권한이 성공적으로 승인되었습니다.", "승인 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadPendingAdmins();
                        }
                        else
                        {
                            MessageBox.Show("승인 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                }
            }
        }

        private async void btnReject_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                var user = button.DataContext as UserProfile;
                if (user != null)
                {
                    var result = MessageBox.Show($"'{user.Name}'님의 관리자 가입 요청을 반려(일반사용자로 강등)하시겠습니까?", "어드민 반려", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (result == MessageBoxResult.Yes)
                    {
                        bool success = await SupabaseService.UpdateUserRoleAsync(user.Id, "일반사용자");
                        if (success)
                        {
                            MessageBox.Show("가입 요청이 반려되어 일반 사용자 권한으로 전환되었습니다.", "반려 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadPendingAdmins();
                        }
                        else
                        {
                            MessageBox.Show("반려 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                }
            }
        }

        private void btnSaveLimits_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("설정된 임계치 설정값이 시스템에 임시 적용되었습니다.", "설정 저장", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void btnRefreshLogs_Click(object sender, RoutedEventArgs e)
        {
            LoadEventLogs();
        }

        private void btnLogout_Click(object sender, RoutedEventArgs e)
        {
            MainWindow loginWindow = new MainWindow();
            loginWindow.Show();
            this.Close();
        }
    }
}
