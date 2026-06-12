using System;
using System.Windows;

namespace SmartDogSystem
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private async void btnLogin_Click(object sender, RoutedEventArgs e)
        {
            string uid = txtID.Text.Trim();
            string upw = txtPW.Password.Trim();

            if (string.IsNullOrWhiteSpace(uid) || string.IsNullOrWhiteSpace(upw))
            {
                MessageBox.Show("아이디와 비밀번호를 모두 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnLogin.IsEnabled = false;
            try
            {
                string? uuid = await SupabaseService.SignInAsync(uid, upw);
                if (uuid != null)
                {
                    UserProfile? profile = await SupabaseService.GetProfileAsync(uuid);
                    if (profile != null)
                    {
                        if (profile.Role == "어드민대기")
                        {
                            MessageBox.Show("어드민 가입 승인 대기 중입니다.\n관리자의 승인이 완료된 후 로그인이 가능합니다.", "로그인 보류", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        else if (profile.Role == "관리자" || profile.Role == "관리자(어드민)")
                        {
                            AdminWindow adminWindow = new AdminWindow(profile);
                            adminWindow.Show();
                            this.Close();
                        }
                        else
                        {
                            UserMonitorWindow monitorWindow = new UserMonitorWindow(profile);
                            monitorWindow.Show();
                            this.Close();
                        }
                    }
                    else
                    {
                        MessageBox.Show("사용자 프로필을 불러오지 못했습니다.", "로그인 오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                else
                {
                    MessageBox.Show("미등록 회원 또는 비밀번호가 불일치합니다.", "로그인 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"로그인 처리 중 에러가 발생했습니다: {ex.Message}", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnLogin.IsEnabled = true;
            }
        }

        private void btnRegister_Click(object sender, RoutedEventArgs e)
        {
            RegisterWindow registerWindow = new RegisterWindow();
            registerWindow.ShowDialog();
        }
    }
}
