using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace SmartDogSystem
{
    public partial class AdminWindow : Window
    {
        private UserProfile _profile;
        private System.Windows.Threading.DispatcherTimer _refreshTimer;
        private bool _isFirstLoad = true;
        private long _selectedDeviceId = 0;

        public AdminWindow(UserProfile adminProfile)
        {
            InitializeComponent();
            _profile = adminProfile;

            txtUserInfo.Text = $"{_profile.Name} 관리자님";

            LoadPendingAdmins();
            LoadAllUsers();
            LoadEventLogs();
            _ = LoadDevicesAndModelsAsync();
            
            _refreshTimer = new System.Windows.Threading.DispatcherTimer();
            _refreshTimer.Interval = TimeSpan.FromSeconds(5);
            _refreshTimer.Tick += RefreshTimer_Tick;
            _refreshTimer.Start();
        }

        private void RefreshTimer_Tick(object? sender, EventArgs e)
        {
            LoadThresholdSettingsAsync();
        }

        private async Task LoadDevicesAndModelsAsync()
        {
            try
            {
                var devices = await SupabaseService.GetAllDevicesAsync();
                cbDeviceSelection.ItemsSource = devices;
                dgRegisteredDevices.ItemsSource = devices;

                if (devices != null && devices.Count > 0)
                {
                    cbDeviceSelection.SelectedIndex = 0;
                }

                // 이벤트 로그용 반려견 필터 콤보박스 아이템 소스 설정
                var pets = await SupabaseService.GetAllPetsAsync();
                if (pets != null)
                {
                    var filterList = new List<Pet>();
                    filterList.Add(new Pet { Id = 0, Name = "전체 반려견" });
                    filterList.AddRange(pets);
                    cbFilterPet.ItemsSource = filterList;
                    cbFilterPet.SelectedIndex = 0; // "전체 반려견" 기본 선택
                }

                var models = await SupabaseService.GetDeviceModelsAsync();
                cbModelSelection.ItemsSource = models;
                if (models != null && models.Count > 0)
                {
                    cbModelSelection.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"장비 및 모델 정보 로딩 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void cbDeviceSelection_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cbDeviceSelection.SelectedItem is Device selectedDev)
            {
                _selectedDeviceId = selectedDev.Id;
                _isFirstLoad = true;
                LoadThresholdSettingsAsync();
            }
        }

        private async void LoadThresholdSettingsAsync()
        {
            if (_selectedDeviceId <= 0) return;
            try
            {
                var settings = await SupabaseService.GetAdminSettingsAsync(_selectedDeviceId);
                if (settings != null)
                {
                    txtCurrentTempHot.Text = $"{settings.TempHot:F1} ℃";
                    txtCurrentTempCold.Text = $"{settings.TempCold:F1} ℃";
                    txtCurrentVibe.Text = $"{settings.VibeMax:F0} Hz";
                    txtCurrentPress.Text = $"{settings.PressMax:F0} Pa";

                    if (_isFirstLoad)
                    {
                        txtLimitTempHot.Text = settings.TempHot.ToString("F1");
                        txtLimitTempCold.Text = settings.TempCold.ToString("F1");
                        txtLimitVibe.Text = settings.VibeMax.ToString("F0");
                        txtLimitPress.Text = settings.PressMax.ToString("F0");
                        _isFirstLoad = false;
                    }
                }
                else
                {
                    txtCurrentTempHot.Text = "--.- ℃";
                    txtCurrentTempCold.Text = "--.- ℃";
                    txtCurrentVibe.Text = "---- Hz";
                    txtCurrentPress.Text = "---- Pa";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"임계치 설정 로드 실패: {ex.Message}");
            }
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

        private async void LoadAllUsers()
        {
            try
            {
                var list = await SupabaseService.GetAllProfilesAsync();
                dgAllUsers.ItemsSource = list;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"전체 사용자 목록 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void LoadEventLogs()
        {
            await LoadEventLogsFilteredAsync();
        }

        private async Task LoadEventLogsFilteredAsync()
        {
            try
            {
                if (cbFilterPet.SelectedValue is long selectedId)
                {
                    if (selectedId == 0)
                    {
                        var logs = await SupabaseService.GetEventLogsAsync();
                        dgEventLogs.ItemsSource = logs;
                    }
                    else
                    {
                        var logs = await SupabaseService.GetEventLogsByPetAsync(selectedId);
                        dgEventLogs.ItemsSource = logs;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"필터링 이벤트 로그 로드 실패: {ex.Message}");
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
                            LoadAllUsers();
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
                            LoadAllUsers();
                        }
                        else
                        {
                            MessageBox.Show("반려 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                }
            }
        }

        private async void btnSaveLimits_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedDeviceId <= 0)
            {
                MessageBox.Show("설정을 저장할 대상 장비를 선택해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (double.TryParse(txtLimitTempHot.Text, out double hot) &&
                double.TryParse(txtLimitTempCold.Text, out double cold) &&
                double.TryParse(txtLimitVibe.Text, out double vibe) &&
                double.TryParse(txtLimitPress.Text, out double press))
            {
                btnSaveLimits.IsEnabled = false;
                bool success = await SupabaseService.UpdateAdminSettingsAsync(_selectedDeviceId, hot, cold, vibe, press);
                if (success)
                {
                    MessageBox.Show("임계치 설정이 데이터베이스에 저장 및 적용되었습니다.", "설정 저장 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadThresholdSettingsAsync();
                }
                else
                {
                    MessageBox.Show("설정 저장에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                btnSaveLimits.IsEnabled = true;
            }
            else
            {
                MessageBox.Show("모든 값을 올바른 숫자로 입력해 주세요.", "입력 형식 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void btnRefreshLogs_Click(object sender, RoutedEventArgs e)
        {
            LoadEventLogs();
        }

        private void btnLogout_Click(object sender, RoutedEventArgs e)
        {
            _refreshTimer?.Stop();
            MainWindow loginWindow = new MainWindow();
            loginWindow.Show();
            this.Close();
        }

        private async void btnRegisterDevice_Click(object sender, RoutedEventArgs e)
        {
            if (cbModelSelection.SelectedValue == null)
            {
                MessageBox.Show("장비 모델을 선택해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string serial = txtNewSerialNumber.Text.Trim();
            if (string.IsNullOrEmpty(serial))
            {
                MessageBox.Show("일련번호(시리얼 번호)를 입력해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            long modelId = (long)cbModelSelection.SelectedValue;

            btnRegisterDevice.IsEnabled = false;
            bool success = await SupabaseService.CreateDeviceAsync(modelId, serial);
            if (success)
            {
                MessageBox.Show("신규 장비가 성공적으로 등록되었습니다.", "등록 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                txtNewSerialNumber.Text = string.Empty;
                await LoadDevicesAndModelsAsync();
            }
            else
            {
                MessageBox.Show("장비 등록에 실패했습니다. 이미 존재하는 시리얼 번호인지 확인해 주세요.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            btnRegisterDevice.IsEnabled = true;
        }

        private async void btnRefreshDevices_Click(object sender, RoutedEventArgs e)
        {
            await LoadDevicesAndModelsAsync();
        }

        private void btnRefreshUsers_Click(object sender, RoutedEventArgs e)
        {
            LoadAllUsers();
        }

        private async void btnDeleteUser_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                var user = button.DataContext as UserProfile;
                if (user != null)
                {
                    var result = MessageBox.Show($"정말로 '{user.Name}' 사용자를 완전히 삭제하시겠습니까?", "사용자 계정 삭제 경고", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (result == MessageBoxResult.Yes)
                    {
                        bool success = await SupabaseService.DeleteUserProfileAsync(user.Id);
                        if (success)
                        {
                            MessageBox.Show("사용자 계정이 성공적으로 삭제되었습니다.", "삭제 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadAllUsers();
                            LoadPendingAdmins();
                        }
                        else
                        {
                            MessageBox.Show("사용자 삭제 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                }
            }
        }

        private async void cbFilterPet_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await LoadEventLogsFilteredAsync();
        }

        private async void btnDeleteDevice_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                var device = button.DataContext as Device;
                if (device != null)
                {
                    var result = MessageBox.Show($"정말로 기기 ID {device.Id} (시리얼: {device.SerialNumber})를 삭제하시겠습니까?\n이 장비에 바인딩된 펫 연동 및 시뮬레이터 설정 정보도 함께 지워집니다.", "장비 삭제 경고", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (result == MessageBoxResult.Yes)
                    {
                        bool success = await SupabaseService.DeleteDeviceAsync(device.Id);
                        if (success)
                        {
                            MessageBox.Show("장비 정보가 데이터베이스에서 성공적으로 삭제되었습니다.", "삭제 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                            await LoadDevicesAndModelsAsync();
                        }
                        else
                        {
                            MessageBox.Show("장비 삭제 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                }
            }
        }

        private void btnShowPetDetails_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                var user = button.DataContext as UserProfile;
                if (user != null)
                {
                    UserPetsDetailWindow detailsWindow = new UserPetsDetailWindow(user);
                    detailsWindow.Owner = this;
                    detailsWindow.ShowDialog();
                }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _refreshTimer?.Stop();
            base.OnClosed(e);
        }
    }
}
