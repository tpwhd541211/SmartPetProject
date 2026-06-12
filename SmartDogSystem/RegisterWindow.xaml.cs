using System;
using System.Linq;
using System.Windows;

namespace SmartDogSystem
{
    public partial class RegisterWindow : Window
    {
        public RegisterWindow()
        {
            InitializeComponent();
        }

        private async void btnSave_Click(object sender, RoutedEventArgs e)
        {
            string id = txtNewID.Text.Trim();
            string pw = txtNewPW.Password.Trim();
            string pwCheck = txtNewPWCheck.Password.Trim();
            string name = txtNewName.Text.Trim();
            string phone = txtNewPhone.Text.Trim();
            string dogName = txtNewDogName.Text.Trim();
            bool requestAdmin = chkRequestAdmin.IsChecked ?? false;

            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(pwCheck) ||
                string.IsNullOrEmpty(name) || string.IsNullOrEmpty(phone) || string.IsNullOrEmpty(dogName))
            {
                MessageBox.Show("모든 항목을 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (pw != pwCheck)
            {
                MessageBox.Show("비밀번호 확인이 일치하지 않습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Normalize Phone format
            string phoneDigits = new string(phone.Where(char.IsDigit).ToArray());
            if (phoneDigits.Length == 11)
            {
                phone = $"{phoneDigits.Substring(0, 3)}-{phoneDigits.Substring(3, 4)}-{phoneDigits.Substring(7, 4)}";
            }
            else
            {
                MessageBox.Show("올바른 전화번호 11자리를 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnSave.IsEnabled = false;
            try
            {
                // 1. Supabase Auth 가입 진행
                var (uuid, signUpError) = await SupabaseService.SignUpAsync(id, pw);
                if (uuid != null)
                {
                    // 2. Profiles 테이블 추가 정보 기입
                    var profile = new UserProfile
                    {
                        Id = uuid,
                        LoginId = id,
                        Name = name,
                        Phone = phone,
                        DogName = dogName,
                        Role = requestAdmin ? "어드민대기" : "일반사용자"
                    };

                    var (success, dbError) = await SupabaseService.CreateProfileAsync(profile);
                    if (success)
                    {
                        string msg = requestAdmin
                            ? "회원가입 요청이 완료되었습니다!\n관리자가 승인해야 어드민 계정 로그인이 가능합니다."
                            : "회원가입이 성공적으로 완료되었습니다!";
                        MessageBox.Show(msg, "회원가입 성공", MessageBoxButton.OK, MessageBoxImage.Information);
                        this.Close();
                    }
                    else
                    {
                        MessageBox.Show($"사용자 세부 데이터 등록에 실패했습니다.\n\n[Supabase DB 오류]: {dbError}", "가입 오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                else
                {
                    MessageBox.Show($"가입에 실패했습니다.\n\n[오류 원인]: {signUpError}", "가입 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"가입 과정 중 에러가 발생했습니다: {ex.Message}", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSave.IsEnabled = true;
            }
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
