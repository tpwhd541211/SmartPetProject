using System;
using System.Threading.Tasks;
using System.Windows;

namespace SmartDogSystem
{
    public partial class ManageDeviceWindow : Window
    {
        private readonly Pet _pet;
        private Device? _currentDevice;

        public ManageDeviceWindow(Pet pet)
        {
            InitializeComponent();
            _pet = pet;
            txtTitle.Text = $"'{_pet.Name}' ({_pet.Species}) 기기 관리";
            
            _ = LoadCurrentDeviceAsync();
        }

        private async Task LoadCurrentDeviceAsync()
        {
            try
            {
                var device = await SupabaseService.GetActiveDeviceForPetAsync(_pet.Id);
                _currentDevice = device;

                Dispatcher.Invoke(() =>
                {
                    if (device != null)
                    {
                        txtCurrentDevice.Text = $"기기 {device.Id} (시리얼: {device.SerialNumber})";
                        btnUnbind.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        txtCurrentDevice.Text = "연동 기기 없음";
                        btnUnbind.Visibility = Visibility.Collapsed;
                    }
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"현재 기기 정보 로딩 중 오류: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void btnUnbind_Click(object sender, RoutedEventArgs e)
        {
            if (_currentDevice == null) return;

            var result = MessageBox.Show($"'{_pet.Name}'에게서 기기 {_currentDevice.Id}의 연동을 해제하시겠습니까?\n해제된 기기는 다시 공용으로 전환됩니다.", "연동 해제 확인", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                btnUnbind.IsEnabled = false;
                bool success = await SupabaseService.UnbindDeviceFromPetAsync(_pet.Id, _currentDevice.Id);
                if (success)
                {
                    MessageBox.Show("기기 연동이 성공적으로 해제되었습니다.", "해제 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("연동 해제 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                btnUnbind.IsEnabled = true;
            }
        }

        private async void btnBind_Click(object sender, RoutedEventArgs e)
        {
            string serial = txtSerialInput.Text.Trim();
            if (string.IsNullOrEmpty(serial))
            {
                MessageBox.Show("일련번호(시리얼 번호)를 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnBind.IsEnabled = false;
            try
            {
                var device = await SupabaseService.GetDeviceBySerialAsync(serial);
                if (device == null)
                {
                    MessageBox.Show("등록되어 있지 않은 장비의 일련번호입니다. 시리얼 번호를 확인해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (device.Status == "사용중")
                {
                    MessageBox.Show("해당 장비는 이미 다른 반려동물에 연동되어 사용 중입니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                bool success = await SupabaseService.BindDeviceToPetAsync(_pet.Id, device.Id);
                if (success)
                {
                    MessageBox.Show($"기기 {device.Id}가 '{_pet.Name}'에게 성공적으로 연동되었습니다.", "연동 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("기기 연동 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"장비 조회/연동 중 예외 발생: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnBind.IsEnabled = true;
            }
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
