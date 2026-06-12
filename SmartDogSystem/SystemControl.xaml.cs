using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace SmartDogSystem
{
    public class CollarStatus
    {
        [JsonPropertyName("pressure")]
        public int Pressure { get; set; }

        [JsonPropertyName("vibration")]
        public int Vibration { get; set; }

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("humidity")]
        public double Humidity { get; set; }

        [JsonPropertyName("dog_status")]
        public string DogStatus { get; set; } = "미착용";

        [JsonPropertyName("lamp0")]
        public bool Lamp0 { get; set; }

        [JsonPropertyName("lamp1")]
        public bool Lamp1 { get; set; }

        [JsonPropertyName("lamp2")]
        public bool Lamp2 { get; set; }

        [JsonPropertyName("lamp3")]
        public bool Lamp3 { get; set; }

        [JsonPropertyName("ac_active")]
        public bool AcActive { get; set; }

        [JsonPropertyName("heater_active")]
        public bool HeaterActive { get; set; }

        [JsonPropertyName("feeder_active")]
        public bool FeederActive { get; set; }
    }

    public class EventLogItem
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("event_name")]
        public string EventName { get; set; } = "";

        [JsonPropertyName("status_from")]
        public string StatusFrom { get; set; } = "";

        [JsonPropertyName("status_to")]
        public string StatusTo { get; set; } = "";

        [JsonPropertyName("captured_sensors")]
        public JsonElement CapturedSensors { get; set; }

        [JsonPropertyName("created_at")]
        public string CreatedAt { get; set; } = "";

        public string CreatedAtLocal
        {
            get
            {
                if (DateTime.TryParse(CreatedAt, out DateTime utcTime))
                {
                    return utcTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                }
                return CreatedAt;
            }
        }

        public string SensorSnapshot
        {
            get
            {
                try
                {
                    var press = CapturedSensors.GetProperty("pressure").GetInt32();
                    var vibe = CapturedSensors.GetProperty("vibration").GetInt32();
                    var temp = CapturedSensors.GetProperty("temperature").GetDouble();
                    return $"압력: {press}Pa | 진동: {vibe}Hz | 온도: {temp:F1}℃";
                }
                catch
                {
                    return CapturedSensors.ToString();
                }
            }
        }
    }

    public partial class SystemControl : Window
    {
        private readonly Brush _normalBrush = (Brush)new BrushConverter().ConvertFrom("#2ECC71");    // 정상 (Green)
        private readonly Brush _inactiveBrush = (Brush)new BrushConverter().ConvertFrom("#ECEFF1");  // 미착용 (Gray)
        private readonly Brush _warningBrush = (Brush)new BrushConverter().ConvertFrom("#FFEA553D");   // 위험/압박 (Red)
        private readonly Brush _hungryBrush = (Brush)new BrushConverter().ConvertFrom("#FFA500");    // 배고픔/더움 (Orange)

        private const string SupabaseUrl = "https://jxdmostrmrxnvzkdmruk.supabase.co";
        private const string SupabaseKey = "sb_publishable_Kwnsw-1SaHRcBEJC4qxfJw_D8dkQQRu";

        private static readonly HttpClient _httpClient = new HttpClient();
        private ClientWebSocket? _webSocket;
        private CancellationTokenSource? _wsCts;
        private bool _isWsConnected = false;
        private int _wsRef = 1;

        private User _user;

        public ObservableCollection<double> VibrationValues { get; set; } = new ObservableCollection<double>();
        public ObservableCollection<double> PressureValues { get; set; } = new ObservableCollection<double>();
        public ISeries[] ChartSeries { get; set; }
        public Axis[] XAxes { get; set; }

        public SystemControl(User loggedInUser)
        {
            InitializeComponent();
            _user = loggedInUser;

            txtUserInfo.Text = $"{_user.Name ?? "사용자"}님 환영합니다.";
            lblRoleTag.Text = $"{_user.Role ?? "일반사용자(보호자)"} 모드";

            if (_user.Role != "관리자(어드민)")
            {
                mainTab.Items.Remove(tabAdmin); 
            }

            ChartSeries = new ISeries[]
            {
                new LineSeries<double>
                {
                    Values = VibrationValues,
                    Name = "진동 센서 (개의 떨림)",
                    Fill = null,
                    Stroke = new SolidColorPaint(SKColors.Orange) { StrokeThickness = 3 },
                    GeometryFill = null,
                    GeometryStroke = null
                },
                new LineSeries<double>
                {
                    Values = PressureValues,
                    Name = "압력 센서 (목줄 압박)",
                    Fill = null,
                    Stroke = new SolidColorPaint(SKColors.Red) { StrokeThickness = 3 },
                    GeometryFill = null,
                    GeometryStroke = null
                }
            };

            XAxes = new Axis[]
            {
                new Axis
                {
                    Labeler = value => "", 
                    ForceStepToMin = true,
                    MinStep = 1
                }
            };

            DataContext = this;

            ConnectSupabaseWebSocket();
            
            SetLockState(false);
        }

        private void SetLockState(bool isAttached)
        {
            btnAc.IsEnabled = isAttached;
            btnHeater.IsEnabled = isAttached;
            btnFeeder.IsEnabled = isAttached;

            if (!isAttached)
            {
                bdDogStatus.Background = _inactiveBrush;
                txtDogStatus.Text = "미착용";
                txtDogStatus.Foreground = (Brush)new BrushConverter().ConvertFrom("#546E7A");
            }
        }

        private async void ConnectSupabaseWebSocket()
        {
            string wsUrl = SupabaseUrl.Replace("https://", "wss://") + "/realtime/v1/websocket?apikey=" + SupabaseKey;
            _webSocket = new ClientWebSocket();
            _wsCts = new CancellationTokenSource();

            try
            {
                await _webSocket.ConnectAsync(new Uri(wsUrl), _wsCts.Token);
                _isWsConnected = true;

                elWsState.Fill = _normalBrush;
                txtWsState.Text = "수집기 연결: 온라인 (실시간)";

                await SendWsMessageAsync("phoenix", "phx_join", new { });
                await SendWsMessageAsync("realtime:pet-collar-channel", "phx_join", new { config = new { broadcast = new { self = true } } });

                _ = StartWsHeartbeatLoopAsync();
                _ = ListenWsMessagesLoopAsync();
            }
            catch (Exception ex)
            {
                _isWsConnected = false;
                elWsState.Fill = _warningBrush;
                txtWsState.Text = "수집기 연결: 통신 오류";
                Console.WriteLine($"WebSocket Connection Fail: {ex.Message}");
            }
        }

        private async Task SendWsMessageAsync(string topic, string eventName, object payload)
        {
            if (_webSocket == null || _webSocket.State != WebSocketState.Open) return;

            var msg = new
            {
                topic = topic,
                @event = eventName,
                payload = payload,
                ref_id = _wsRef++.ToString()
            };

            string json = JsonSerializer.Serialize(msg);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _wsCts!.Token);
        }

        private async Task StartWsHeartbeatLoopAsync()
        {
            while (_isWsConnected && _webSocket != null && _webSocket.State == WebSocketState.Open)
            {
                try
                {
                    await SendWsMessageAsync("phoenix", "heartbeat", new { });
                }
                catch
                {
                }
                await Task.Delay(30000);
            }
        }

        private async Task ListenWsMessagesLoopAsync()
        {
            var buffer = new byte[8192];
            while (_isWsConnected && _webSocket != null && _webSocket.State == WebSocketState.Open)
            {
                try
                {
                    var result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), _wsCts!.Token);
                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        ParseRealtimeMessage(json);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"WebSocket Receive Error: {ex.Message}");
                    break;
                }
            }

            _isWsConnected = false;
            Dispatcher.Invoke(() =>
            {
                elWsState.Fill = _warningBrush;
                txtWsState.Text = "수집기 연결: 오프라인 (재시도 중)";
            });
            await Task.Delay(5000);
            ConnectSupabaseWebSocket();
        }

        private void ParseRealtimeMessage(string json)
        {
            try
            {
                using (var doc = JsonDocument.Parse(json))
                {
                    var root = doc.RootElement;
                    var eventName = root.GetProperty("event").GetString();
                    
                    if (eventName == "broadcast")
                    {
                        var payload = root.GetProperty("payload");
                        var subEvent = payload.GetProperty("event").GetString();

                        if (subEvent == "sensor_data")
                        {
                            var innerData = payload.GetProperty("payload");
                            var status = JsonSerializer.Deserialize<CollarStatus>(innerData.GetRawText());
                            if (status != null)
                            {
                                Dispatcher.Invoke(() => UpdateCollarUI(status));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Parse error: {ex.Message}");
            }
        }

        private CollarStatus? _lastStatus;

        private void UpdateCollarUI(CollarStatus status)
        {
            _lastStatus = status;

            txtValTemp.Text = $"{status.Temperature:F1} ℃";
            txtValHumid.Text = $"{status.Humidity:F1} %";
            txtValVibe.Text = $"{status.Vibration} Hz";
            txtValPress.Text = $"{status.Pressure} Pa";

            txtDogStatus.Text = status.DogStatus;
            switch (status.DogStatus)
            {
                case "정상":
                    bdDogStatus.Background = _normalBrush;
                    txtDogStatus.Foreground = Brushes.White;
                    break;
                case "미착용":
                    bdDogStatus.Background = _inactiveBrush;
                    txtDogStatus.Foreground = (Brush)new BrushConverter().ConvertFrom("#546E7A");
                    break;
                case "배고픔":
                case "더움":
                case "추움":
                    bdDogStatus.Background = _hungryBrush;
                    txtDogStatus.Foreground = Brushes.White;
                    break;
                case "압박":
                    bdDogStatus.Background = _warningBrush;
                    txtDogStatus.Foreground = Brushes.White;
                    break;
            }

            SetLockState(status.Lamp0);

            VibrationValues.Add(status.Vibration);
            PressureValues.Add(status.Pressure);

            if (VibrationValues.Count > 30) VibrationValues.RemoveAt(0);
            if (PressureValues.Count > 30) PressureValues.RemoveAt(0);
        }

        private async Task SendControlBroadcastAsync(bool acActive, bool heaterActive, bool feederActive)
        {
            if (!_isWsConnected || _webSocket == null || _webSocket.State != WebSocketState.Open) return;

            try
            {
                var payload = new
                {
                    type = "broadcast",
                    @event = "control_command",
                    payload = new
                    {
                        ac_active = acActive,
                        heater_active = heaterActive,
                        feeder_active = feederActive
                    }
                };
                await SendWsMessageAsync("realtime:pet-collar-channel", "broadcast", payload);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Broadcast control error: {ex.Message}");
            }
        }

        private async void btnAc_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            bool feeder = _lastStatus?.FeederActive ?? false;
            await SendControlBroadcastAsync(true, false, feeder);
        }

        private async void btnAc_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            bool feeder = _lastStatus?.FeederActive ?? false;
            await SendControlBroadcastAsync(false, false, feeder);
        }

        private async void btnHeater_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            bool feeder = _lastStatus?.FeederActive ?? false;
            await SendControlBroadcastAsync(false, true, feeder);
        }

        private async void btnHeater_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            bool feeder = _lastStatus?.FeederActive ?? false;
            await SendControlBroadcastAsync(false, false, feeder);
        }

        private async void btnFeeder_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            bool ac = _lastStatus?.AcActive ?? false;
            bool heater = _lastStatus?.HeaterActive ?? false;
            await SendControlBroadcastAsync(ac, heater, true);
        }

        private async void btnFeeder_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            bool ac = _lastStatus?.AcActive ?? false;
            bool heater = _lastStatus?.HeaterActive ?? false;
            await SendControlBroadcastAsync(ac, heater, false);
        }

        private async void btnRefreshLogs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/event_logs?order=created_at.desc&limit=50";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        var items = JsonSerializer.Deserialize<List<EventLogItem>>(json);
                        dgEventLogs.ItemsSource = items;
                    }
                    else
                    {
                        MessageBox.Show("로그 조회 실패");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"에러: {ex.Message}");
            }
        }

        private void btnSaveLimits_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("임계치 설정값이 시스템에 임시 적용되었습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void btnLogout_Click(object sender, RoutedEventArgs e)
        {
            _wsCts?.Cancel();
            _webSocket?.Dispose();

            MainWindow loginWindow = new MainWindow();
            loginWindow.Show();
            this.Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _wsCts?.Cancel();
            _webSocket?.Dispose();
            base.OnClosed(e);
        }
    }
}
