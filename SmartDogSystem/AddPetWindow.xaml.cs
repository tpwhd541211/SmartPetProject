using System;
using System.Windows;

namespace SmartDogSystem
{
    public partial class AddPetWindow : Window
    {
        private string _ownerId;

        public AddPetWindow(string ownerId)
        {
            InitializeComponent();
            _ownerId = ownerId;
        }

        private async void btnSave_Click(object sender, RoutedEventArgs e)
        {
            string petName = txtPetName.Text.Trim();
            string species = txtPetSpecies.Text.Trim();
            string serial = txtDeviceSerial.Text.Trim();

            if (string.IsNullOrEmpty(petName) || string.IsNullOrEmpty(species) || string.IsNullOrEmpty(serial))
            {
                MessageBox.Show("모든 항목을 올바르게 기입해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnSave.IsEnabled = false;
            try
            {
                // 1. 시리얼 검증
                var device = await SupabaseService.GetDeviceBySerialAsync(serial);
                if (device == null)
                {
                    MessageBox.Show("존재하지 않는 장비 등록 코드입니다.\n관리자가 등록한 시리얼 코드를 기입해 주세요.", "연동 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                    btnSave.IsEnabled = true;
                    return;
                }
                if (device.Status == "사용중")
                {
                    MessageBox.Show("이미 다른 사용자가 등록하여 사용 중인 장비입니다.", "연동 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                    btnSave.IsEnabled = true;
                    return;
                }
                if (device.Status == "비활성")
                {
                    MessageBox.Show("비활성화된 장비이므로 등록할 수 없습니다.", "연동 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                    btnSave.IsEnabled = true;
                    return;
                }

                // 2. 펫 등록
                long? petId = await SupabaseService.CreatePetAsync(_ownerId, petName, species);
                if (petId == null)
                {
                    MessageBox.Show("반려동물 정보 생성에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    btnSave.IsEnabled = true;
                    return;
                }

                // 3. 기기 연동 바인딩
                bool bindSuccess = await SupabaseService.BindDeviceToPetAsync(petId.Value, device.Id);
                if (bindSuccess)
                {
                    MessageBox.Show("새로운 반려동물과 기기가 성공적으로 연동되었습니다!", "등록 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("반려동물은 생성되었으나 장비 연동 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"등록 과정 중 예외가 발생했습니다: {ex.Message}", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            btnSave.IsEnabled = true;
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
