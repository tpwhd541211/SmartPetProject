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
            string deviceSerial = txtNewDeviceSerial.Text.Trim();
            bool requestAdmin = chkRequestAdmin.IsChecked ?? false;

            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(pwCheck) ||
                string.IsNullOrEmpty(name) || string.IsNullOrEmpty(phone) || string.IsNullOrEmpty(dogName))
            {
                MessageBox.Show("모든 항목을 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!requestAdmin && string.IsNullOrEmpty(deviceSerial))
            {
                MessageBox.Show("일반 사용자는 장비 등록 코드를 반드시 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                Device? targetDevice = null;
                if (!requestAdmin)
                {
                    // 1. 장비 시리얼 번호 존재 및 사용 가능 여부 검증
                    targetDevice = await SupabaseService.GetDeviceBySerialAsync(deviceSerial);
                    if (targetDevice == null)
                    {
                        MessageBox.Show("존재하지 않는 장비 등록 코드입니다.\n관리자가 등록한 시리얼 코드를 입력해 주세요.", "장비 확인 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                        btnSave.IsEnabled = true;
                        return;
                    }
                    if (targetDevice.Status == "사용중")
                    {
                        MessageBox.Show("이미 다른 사용자가 등록하여 사용 중인 장비입니다.", "장비 확인 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                        btnSave.IsEnabled = true;
                        return;
                    }
                    if (targetDevice.Status == "비활성")
                    {
                        MessageBox.Show("비활성화된 장비이므로 등록할 수 없습니다. 관리자에게 문의하세요.", "장비 확인 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                        btnSave.IsEnabled = true;
                        return;
                    }
                }

                // 2. Supabase Auth 가입 진행
                var (uuid, signUpError) = await SupabaseService.SignUpAsync(id, pw);
                if (uuid != null)
                {
                    // 3. Profiles 테이블 추가 정보 기입
                    var profile = new UserProfile
                    {
                        Id = uuid,
                        LoginId = id,
                        Name = name,
                        Phone = phone,
                        DogName = dogName, // 레거시 프로퍼티 호환성 유지
                        Role = requestAdmin ? "어드민대기" : "일반사용자"
                    };

                    var (success, dbError) = await SupabaseService.CreateProfileAsync(profile);
                    if (success)
                    {
                        if (!requestAdmin && targetDevice != null)
                        {
                            // 4. 반려동물(Pet) 객체 생성 및 장비 연동 진행
                            long? petId = await SupabaseService.CreatePetAsync(uuid, dogName, "강아지");
                            if (petId != null)
                            {
                                bool bindSuccess = await SupabaseService.BindDeviceToPetAsync(petId.Value, targetDevice.Id);
                                if (!bindSuccess)
                                {
                                    MessageBox.Show("사용자 가입은 성공했으나, 장비 연동 중 오류가 발생했습니다.\n로그인 후 마이페이지에서 다시 연동해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                                }
                            }
                        }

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
