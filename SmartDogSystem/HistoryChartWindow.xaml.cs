using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.Defaults;
using SkiaSharp;

namespace SmartDogSystem
{
    public partial class HistoryChartWindow : Window
    {
        public ObservableCollection<ISeries> TempHumidSeries { get; set; } = new ObservableCollection<ISeries>();
        public ObservableCollection<ISeries> PressureSeries { get; set; } = new ObservableCollection<ISeries>();
        public ObservableCollection<ISeries> VibrationSeries { get; set; } = new ObservableCollection<ISeries>();
        public Axis[] XAxes { get; set; } = new Axis[] { new Axis { LabelsRotation = 15 } };

        public HistoryChartWindow()
        {
            InitializeComponent();
            DataContext = this;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync(1); // 기본 1일치
        }

        private async void Filter_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            if (rbDaily.IsChecked == true)
                await LoadDataAsync(1);
            else if (rbWeekly.IsChecked == true)
                await LoadDataAsync(7);
            else if (rbMonthly.IsChecked == true)
                await LoadDataAsync(30);
        }

        private async Task LoadDataAsync(int days)
        {
            var historyData = await SupabaseService.GetSensorHistoryAsync(days);
            
            // 데이터가 없어도 기본 빈 차트 표시
            var tempPoints = new List<DateTimePoint>();
            var humidPoints = new List<DateTimePoint>();
            var pressPoints = new List<DateTimePoint>();
            var vibePoints = new List<DateTimePoint>();

            if (historyData != null && historyData.Any())
            {
                foreach (var data in historyData.OrderBy(x => x.CreatedAt))
                {
                    tempPoints.Add(new DateTimePoint(data.CreatedAt, data.Temperature));
                    humidPoints.Add(new DateTimePoint(data.CreatedAt, data.Humidity));
                    pressPoints.Add(new DateTimePoint(data.CreatedAt, data.Pressure));
                    vibePoints.Add(new DateTimePoint(data.CreatedAt, data.Vibration));
                }
            }
            else
            {
                // 데이터가 없을 때 더미 값 (UI 테스트용)
                tempPoints.Add(new DateTimePoint(DateTime.Now, 0));
                humidPoints.Add(new DateTimePoint(DateTime.Now, 0));
                pressPoints.Add(new DateTimePoint(DateTime.Now, 0));
                vibePoints.Add(new DateTimePoint(DateTime.Now, 0));
            }

            TempHumidSeries.Clear();
            TempHumidSeries.Add(new LineSeries<DateTimePoint>
            {
                Name = "온도(℃)",
                Values = tempPoints,
                GeometrySize = 4,
                LineSmoothness = 0.5,
                Stroke = new SolidColorPaint(SKColors.Orange, 2)
            });
            TempHumidSeries.Add(new LineSeries<DateTimePoint>
            {
                Name = "습도(%)",
                Values = humidPoints,
                GeometrySize = 4,
                LineSmoothness = 0.5,
                Stroke = new SolidColorPaint(SKColors.SkyBlue, 2)
            });

            PressureSeries.Clear();
            PressureSeries.Add(new LineSeries<DateTimePoint>
            {
                Name = "압력(Pa)",
                Values = pressPoints,
                GeometrySize = 4,
                LineSmoothness = 0.5,
                Stroke = new SolidColorPaint(SKColors.Purple, 2)
            });

            VibrationSeries.Clear();
            VibrationSeries.Add(new LineSeries<DateTimePoint>
            {
                Name = "진동(Hz)",
                Values = vibePoints,
                GeometrySize = 4,
                LineSmoothness = 0.5,
                Stroke = new SolidColorPaint(SKColors.LimeGreen, 2)
            });

            // X축 레이블 포맷 (범위 이탈 방지)
            string fmt = days <= 1 ? "HH:mm" : "MM/dd HH:mm";
            XAxes[0].Labeler = value =>
            {
                try
                {
                    long ticks = (long)value;
                    if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
                        return "";
                    return new DateTime(ticks).ToString(fmt);
                }
                catch
                {
                    return "";
                }
            };
        }
    }
}
