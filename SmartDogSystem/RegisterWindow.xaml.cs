using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SmartDogSystem
{
    public partial class RegisterWindow : Window
    {
        public RegisterWindow()
        {
            InitializeComponent();
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            string newId = txtNewID.Text.Trim();
            string newPw = txtNewPW.Password.Trim();
            string newPwCheck = txtNewPWCheck.Password.Trim();
            string newName = txtNewName.Text.Trim();
            string newPhone = txtNewPhone.Text.Trim();
            string newEmail = txtNewEmail.Text.Trim();

            string newRole = "";
            if (txtNewRole.SelectedItem != null)
            {
                var selectedItem = (ComboBoxItem)txtNewRole.SelectedItem;
                newRole = selectedItem.Content.ToString() ?? "";
            }

            string newGender = "";
            if (txtNewGender1.IsChecked == true) newGender = "남자";
            else if (txtNewGender2.IsChecked == true) newGender = "여자";

            string phoneDigits = new string(newPhone.Where(char.IsDigit).ToArray());
            if (phoneDigits.Length == 11)
            {
                newPhone = $"{phoneDigits.Substring(0, 3)}-{phoneDigits.Substring(3, 4)}-{phoneDigits.Substring(7, 4)}";
            }
            else
            {
                MessageBox.Show("전화번호 11자리를 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrEmpty(newId) || string.IsNullOrEmpty(newPw) || string.IsNullOrEmpty(newPwCheck) || 
                string.IsNullOrEmpty(newName) || string.IsNullOrEmpty(newPhone) || string.IsNullOrEmpty(newRole) || string.IsNullOrEmpty(newGender))
            {
                MessageBox.Show("모든 항목을 입력하세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (newPw != newPwCheck)
            {
                MessageBox.Show("비밀번호 확인이 일치하지 않습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (UserData context = new UserData())
                {
                    if (context.Users != null)
                    {
                        bool alreadyExists = context.Users.Any(user => user.Id == newId);
                        if (alreadyExists)
                        {
                            MessageBox.Show("이미 사용 중인 아이디입니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        User newUser = new User
                        {
                            Id = newId,
                            Pw = newPw,
                            Name = newName,
                            Phone = newPhone,
                            Email = newEmail,
                            Role = newRole,
                            Gender = newGender
                        };

                        context.Users.Add(newUser);
                        context.SaveChanges();
                    }
                }
                MessageBox.Show("회원가입이 완료되었습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"저장 중 오류가 발생했습니다: {ex.Message}", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
