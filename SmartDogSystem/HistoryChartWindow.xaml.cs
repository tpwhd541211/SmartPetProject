using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.Defaults;
using SkiaSharp;

namespace SmartDogSystem
{
    public partial class HistoryChartWindow : Window, INotifyPropertyChanged
    {
        public ObservableCollection<ISeries> TempSeries { get; set; } = new ObservableCollection<ISeries>();
        public ObservableCollection<ISeries> HumidSeries { get; set; } = new ObservableCollection<ISeries>();
        public ObservableCollection<ISeries> PressureSeries { get; set; } = new ObservableCollection<ISeries>();
        public ObservableCollection<ISeries> VibrationSeries { get; set; } = new ObservableCollection<ISeries>();

        private Axis[] _xAxesTemp;
        private Axis[] _xAxesHumid;
        private Axis[] _xAxesPressure;
        private Axis[] _xAxesVibration;

        public Axis[] XAxesTemp
        {
            get => _xAxesTemp;
            set { _xAxesTemp = value; OnPropertyChanged(); }
        }

        public Axis[] XAxesHumid
        {
            get => _xAxesHumid;
            set { _xAxesHumid = value; OnPropertyChanged(); }
        }

        public Axis[] XAxesPressure
        {
            get => _xAxesPressure;
            set { _xAxesPressure = value; OnPropertyChanged(); }
        }

        public Axis[] XAxesVibration
        {
            get => _xAxesVibration;
            set { _xAxesVibration = value; OnPropertyChanged(); }
        }

        private Axis[] _yAxesTemp;
        private Axis[] _yAxesHumid;
        private Axis[] _yAxesPressure;
        private Axis[] _yAxesVibration;

        public Axis[] YAxesTemp
        {
            get => _yAxesTemp;
            set { _yAxesTemp = value; OnPropertyChanged(); }
        }

        public Axis[] YAxesHumid
        {
            get => _yAxesHumid;
            set { _yAxesHumid = value; OnPropertyChanged(); }
        }

        public Axis[] YAxesPressure
        {
            get => _yAxesPressure;
            set { _yAxesPressure = value; OnPropertyChanged(); }
        }

        public Axis[] YAxesVibration
        {
            get => _yAxesVibration;
            set { _yAxesVibration = value; OnPropertyChanged(); }
        }

        private readonly string _ownerId;
        private readonly long _initialPetId;
        private long _deviceId = 0;
        private bool _isInitialized = false;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public HistoryChartWindow(string ownerId, long initialPetId)
        {
            InitializeComponent();
            _ownerId = ownerId;
            _initialPetId = initialPetId;
            
            // 프리미엄 축 디자인을 위한 공통 페인트 선언
            var textPaint = new SolidColorPaint(SKColor.Parse("#475569"));
            var separatorPaint = new SolidColorPaint(SKColor.Parse("#F1F5F9")) { StrokeThickness = 1 };

            // X축 초기 세팅
            _xAxesTemp = new Axis[] { new Axis { LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            _xAxesHumid = new Axis[] { new Axis { LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            _xAxesPressure = new Axis[] { new Axis { LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            _xAxesVibration = new Axis[] { new Axis { LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };

            // Y축 범위 수동 조절 설정 (피부 온도는 0~45℃, 습도는 0~100%, 압력은 0~5000Pa, 진동은 0~5000Hz)
            _yAxesTemp = new Axis[] { new Axis { MinLimit = 0, MaxLimit = 45, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };

            _yAxesHumid = new Axis[] { new Axis { MinLimit = 0, MaxLimit = 100, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            _yAxesPressure = new Axis[] { new Axis { MinLimit = 0, MaxLimit = 5000, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            _yAxesVibration = new Axis[] { new Axis { MinLimit = 0, MaxLimit = 5000, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };

            DataContext = this;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadPetsAsync();
            _isInitialized = true;
            await RefreshActivePetDataAsync();
        }

        private async Task LoadPetsAsync()
        {
            try
            {
                var pets = await SupabaseService.GetPetsByOwnerAsync(_ownerId);
                if (pets != null && pets.Any())
                {
                    cbPetSelection.ItemsSource = pets;
                    
                    // 초기 진입 시 요청받은 펫을 ComboBox에서 선택 처리
                    var selectTarget = pets.FirstOrDefault(p => p.Id == _initialPetId);
                    if (selectTarget != null)
                    {
                        cbPetSelection.SelectedItem = selectTarget;
                    }
                    else
                    {
                        cbPetSelection.SelectedIndex = 0;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"반려견 리스트 로드 중 오류: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void cbPetSelection_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            await RefreshActivePetDataAsync();
        }

        private async void Filter_Checked(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            await RefreshActivePetDataAsync();
        }

        private async Task RefreshActivePetDataAsync()
        {
            if (cbPetSelection.SelectedItem is Pet selectedPet)
            {
                var device = await SupabaseService.GetActiveDeviceForPetAsync(selectedPet.Id);
                if (device != null)
                {
                    _deviceId = device.Id;
                    int days = 1;
                    if (rbDaily.IsChecked == true) days = 1;
                    else if (rbWeekly.IsChecked == true) days = 7;
                    else if (rbMonthly.IsChecked == true) days = 365;

                    await LoadDataAsync(days);
                }
                else
                {
                    _deviceId = 0;
                    ClearAllSeries();
                    MessageBox.Show($"'{selectedPet.Name}' 반려견에게 연동된 장비가 존재하지 않습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void ClearAllSeries()
        {
            TempSeries.Clear();
            HumidSeries.Clear();
            PressureSeries.Clear();
            VibrationSeries.Clear();

            // X축 배열을 새로 인스턴스화하여 갱신 알림 전송 (바인딩 갱신)
            var textPaint = new SolidColorPaint(SKColor.Parse("#475569"));
            var separatorPaint = new SolidColorPaint(SKColor.Parse("#F1F5F9")) { StrokeThickness = 1 };

            XAxesTemp = new Axis[] { new Axis { LabelsRotation = 15, Labels = null, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            XAxesHumid = new Axis[] { new Axis { LabelsRotation = 15, Labels = null, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            XAxesPressure = new Axis[] { new Axis { LabelsRotation = 15, Labels = null, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            XAxesVibration = new Axis[] { new Axis { LabelsRotation = 15, Labels = null, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
        }

        private async Task LoadDataAsync(int days)
        {
            if (_deviceId <= 0) return;

            var historyData = await SupabaseService.GetSensorHistoryAsync(_deviceId, days);
            
            var labels = new List<string>();
            var tempValues = new List<double>();
            var humidValues = new List<double>();
            var pressValues = new List<double>();
            var vibeValues = new List<double>();

            if (days == 1)
            {
                // 일간: 1시 ~ 24시 (총 24시간)
                for (int h = 1; h <= 24; h++)
                {
                    labels.Add($"{h}시");
                }

                // 각 데이터의 Hour+1 (1~24) 기준으로 그룹화
                var grouped = historyData?
                    .GroupBy(x => x.CreatedAt.ToLocalTime().Hour + 1)
                    .ToDictionary(g => g.Key, g => g.ToList()) ?? new Dictionary<int, List<SensorHistory>>();

                for (int h = 1; h <= 24; h++)
                {
                    if (grouped.TryGetValue(h, out var list) && list.Any())
                    {
                        tempValues.Add(list.Average(x => x.Temperature));
                        humidValues.Add(list.Average(x => x.Humidity));
                        pressValues.Add(list.Average(x => x.Pressure));
                        vibeValues.Add(list.Average(x => x.Vibration));
                    }
                    else
                    {
                        tempValues.Add(0);
                        humidValues.Add(0);
                        pressValues.Add(0);
                        vibeValues.Add(0);
                    }
                }
            }
            else if (days == 7)
            {
                // 주간: 월요일 ~ 일요일 (총 7일)
                string[] dayNames = { "월요일", "화요일", "수요일", "목요일", "금요일", "토요일", "일요일" };
                labels.AddRange(dayNames);

                // DayOfWeek를 월요일=0, 화요일=1 ... 일요일=6 으로 매핑
                var grouped = historyData?
                    .GroupBy(x => ((int)x.CreatedAt.ToLocalTime().DayOfWeek + 6) % 7)
                    .ToDictionary(g => g.Key, g => g.ToList()) ?? new Dictionary<int, List<SensorHistory>>();

                for (int i = 0; i < 7; i++)
                {
                    if (grouped.TryGetValue(i, out var list) && list.Any())
                    {
                        tempValues.Add(list.Average(x => x.Temperature));
                        humidValues.Add(list.Average(x => x.Humidity));
                        pressValues.Add(list.Average(x => x.Pressure));
                        vibeValues.Add(list.Average(x => x.Vibration));
                    }
                    else
                    {
                        tempValues.Add(0);
                        humidValues.Add(0);
                        pressValues.Add(0);
                        vibeValues.Add(0);
                    }
                }
            }
            else
            {
                // 월간: 1월 ~ 12월 (총 12달)
                for (int m = 1; m <= 12; m++)
                {
                    labels.Add($"{m}월");
                }

                // Month (1~12) 기준으로 그룹화
                var grouped = historyData?
                    .GroupBy(x => x.CreatedAt.ToLocalTime().Month)
                    .ToDictionary(g => g.Key, g => g.ToList()) ?? new Dictionary<int, List<SensorHistory>>();

                for (int m = 1; m <= 12; m++)
                {
                    if (grouped.TryGetValue(m, out var list) && list.Any())
                    {
                        tempValues.Add(list.Average(x => x.Temperature));
                        humidValues.Add(list.Average(x => x.Humidity));
                        pressValues.Add(list.Average(x => x.Pressure));
                        vibeValues.Add(list.Average(x => x.Vibration));
                    }
                    else
                    {
                        tempValues.Add(0);
                        humidValues.Add(0);
                        pressValues.Add(0);
                        vibeValues.Add(0);
                    }
                }
            }

            var textPaint = new SolidColorPaint(SKColor.Parse("#475569"));
            var separatorPaint = new SolidColorPaint(SKColor.Parse("#F1F5F9")) { StrokeThickness = 1 };

            // ⚠️ 핵심 솔루션: Axis 배열 자체를 매번 새로 인스턴스화하여 대입 ➡️ OnPropertyChanged() 유발
            // 이를 통해 CartesianChart가 X축 바인딩 데이터 교체를 감지하여 잔상이 남지 않고 온전히 다시 그립니다.
            XAxesTemp = new Axis[] { new Axis { Labels = labels, LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            XAxesHumid = new Axis[] { new Axis { Labels = labels, LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            XAxesPressure = new Axis[] { new Axis { Labels = labels, LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };
            XAxesVibration = new Axis[] { new Axis { Labels = labels, LabelsRotation = 15, LabelsPaint = textPaint, SeparatorsPaint = separatorPaint } };

            // 1. 피부 온도 (℃)
            TempSeries.Clear();
            TempSeries.Add(new LineSeries<double>
            {
                Name = "피부 온도",
                Values = tempValues,
                GeometrySize = 5,
                LineSmoothness = 0.4,
                Stroke = new SolidColorPaint(SKColor.Parse("#F59E0B"), 3),
                Fill = new SolidColorPaint(SKColor.Parse("#40FEF3C7")),
                GeometryFill = new SolidColorPaint(SKColor.Parse("#F59E0B")),
                GeometryStroke = new SolidColorPaint(SKColors.White, 2)
            });

            // 2. 주변 습도 (%)
            HumidSeries.Clear();
            HumidSeries.Add(new LineSeries<double>
            {
                Name = "주변 습도",
                Values = humidValues,
                GeometrySize = 5,
                LineSmoothness = 0.4,
                Stroke = new SolidColorPaint(SKColor.Parse("#0EA5E9"), 3),
                Fill = new SolidColorPaint(SKColor.Parse("#40E0F2FE")),
                GeometryFill = new SolidColorPaint(SKColor.Parse("#0EA5E9")),
                GeometryStroke = new SolidColorPaint(SKColors.White, 2)
            });

            // 3. 목줄 압력 (Pa)
            PressureSeries.Clear();
            PressureSeries.Add(new LineSeries<double>
            {
                Name = "목줄 압력",
                Values = pressValues,
                GeometrySize = 5,
                LineSmoothness = 0.4,
                Stroke = new SolidColorPaint(SKColor.Parse("#8B5CF6"), 3),
                Fill = new SolidColorPaint(SKColor.Parse("#40F5F3FF")),
                GeometryFill = new SolidColorPaint(SKColor.Parse("#8B5CF6")),
                GeometryStroke = new SolidColorPaint(SKColors.White, 2)
            });

            // 4. 개의 떨림 (진동, Hz)
            VibrationSeries.Clear();
            VibrationSeries.Add(new LineSeries<double>
            {
                Name = "진동 세기",
                Values = vibeValues,
                GeometrySize = 5,
                LineSmoothness = 0.4,
                Stroke = new SolidColorPaint(SKColor.Parse("#10B981"), 3),
                Fill = new SolidColorPaint(SKColor.Parse("#40D1FAE5")),
                GeometryFill = new SolidColorPaint(SKColor.Parse("#10B981")),
                GeometryStroke = new SolidColorPaint(SKColors.White, 2)
            });
        }
    }
}
