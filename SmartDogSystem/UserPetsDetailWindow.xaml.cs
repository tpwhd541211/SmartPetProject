using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;

namespace SmartDogSystem
{
    public class PetDetailItem
    {
        public long PetId { get; set; }
        public string PetName { get; set; } = string.Empty;
        public string Species { get; set; } = string.Empty;
        public string DeviceInfo { get; set; } = "연동 없음";
        public string CreatedAtLocal { get; set; } = string.Empty;
    }

    public partial class UserPetsDetailWindow : Window
    {
        private readonly UserProfile _user;

        public UserPetsDetailWindow(UserProfile user)
        {
            InitializeComponent();
            _user = user;
            txtTitle.Text = $"'{_user.Name}' ({_user.LoginId}) 보호자님의 반려견 상세 명단";

            _ = LoadPetDetailsAsync();
        }

        private async Task LoadPetDetailsAsync()
        {
            var items = new List<PetDetailItem>();
            try
            {
                if (_user.Pets != null && _user.Pets.Count > 0)
                {
                    foreach (var pet in _user.Pets)
                    {
                        var item = new PetDetailItem
                        {
                            PetId = pet.Id,
                            PetName = pet.Name,
                            Species = pet.Species,
                            CreatedAtLocal = pet.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
                        };

                        // 각 펫에 연결된 활성화된 기기 비동기 조회
                        var device = await SupabaseService.GetActiveDeviceForPetAsync(pet.Id);
                        if (device != null)
                        {
                            item.DeviceInfo = $"기기 {device.Id} (시리얼: {device.SerialNumber})";
                        }

                        items.Add(item);
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    dgPets.ItemsSource = items;
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"반려견 상세 정보를 처리하는 중 오류 발생: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
