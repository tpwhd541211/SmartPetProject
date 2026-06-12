using System;
using System.Linq;
using System.Windows;

namespace SmartDogSystem
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            
            try
            {
                using (var db = new UserData())
                {
                    db.Database.EnsureCreated();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"DB 초기화 실패: {ex.Message}");
            }
        }

        private void Cancel()
        {
            txtID.Clear();
            txtPW.Clear();
        }

        private void btnLogin_Click(object sender, RoutedEventArgs e)
        {
            var uid = txtID.Text;
            var upw = txtPW.Text;

            if (string.IsNullOrWhiteSpace(uid) || string.IsNullOrWhiteSpace(upw))
            {
                MessageBox.Show("아이디와 비밀번호를 모두 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (UserData context = new UserData())
                {
                    User? foundUser = context.Users?.FirstOrDefault(user => user.Id == uid && user.Pw == upw);
                    if (foundUser != null)
                    {
                        GrantAccess(foundUser);
                        Cancel();
                        this.Close();
                    }
                    else
                    {
                        MessageBox.Show("미등록 회원 또는 비밀번호 불일치입니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                        Cancel();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"로그인 에러: {ex.Message}", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void GrantAccess(User loggedInUser)
        {
            SystemControl systemControl = new SystemControl(loggedInUser);
            systemControl.Show();
        }

        private void btnRegister_Click(object sender, RoutedEventArgs e)
        {
            RegisterWindow registerWindow = new RegisterWindow();
            registerWindow.Show();
        }
    }
}
