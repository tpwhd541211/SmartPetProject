using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace SmartDogSystem
{
    public partial class UserMonitorWindow : Window
    {
        private readonly Brush _normalBrush = (Brush)new BrushConverter().ConvertFrom("#10B981");    // 정상 (Emerald Green)
        private readonly Brush _inactiveBrush = (Brush)new BrushConverter().ConvertFrom("#475569");  // 미착용 (Slate Gray)
        private readonly Brush _warningBrush = (Brush)new BrushConverter().ConvertFrom("#F43F5E");   // 위험/압박 (Rose)
        private readonly Brush _hungryBrush = (Brush)new BrushConverter().ConvertFrom("#F59E0B");    // 배고픔/더움 (Amber/Yellow)

        private ClientWebSocket? _webSocket;
        private CancellationTokenSource? _wsCts;
        private bool _isWsConnected = false;
        private int _wsRef = 1;

        private UserProfile _profile;

        // 시뮬레이션 상태 플래그 및 오프셋
        private bool _forceHotActive = false;
        private bool _forceColdActive = false;
        private bool _forceHungryActive = false;
        private bool _forcePressureActive = false;

        private double _tempOffset = 0.0;
        private double _vibeOffset = 0.0;
        private double _pressOffset = 0.0;

        private bool _isCollarReliefActive = false;
        private DispatcherTimer? _simulationTimer;

        // 압력 감지 상태 머신 변수
        private int _pressureSeqState = 0; // 0: 대기/착용, 1: 해제감지, 2: 재착용감지 및 대기
        private bool _pressurePopupShown = false;

        private CollarStatus? _lastStatus;

        public ObservableCollection<double> VibrationValues { get; set; } = new ObservableCollection<double>();
        public ObservableCollection<double> PressureValues { get; set; } = new ObservableCollection<double>();
        public ISeries[] ChartSeries { get; set; }
        public Axis[] XAxes { get; set; }
        public Axis[] YAxes { get; set; }

        public UserMonitorWindow(UserProfile userProfile)
        {
            InitializeComponent();
            _profile = userProfile;

            txtUserInfo.Text = $"{_profile.Name} 보호자님";
            txtDogName.Text = $"{_profile.DogName} (반려견)";

            // Line chart setup
            ChartSeries = new ISeries[]
            {
                new LineSeries<double>
                {
                    Values = VibrationValues,
                    Name = "진동 (개의 떨림)",
                    Fill = null,
                    Stroke = new SolidColorPaint(SKColor.Parse("#F59E0B")) { StrokeThickness = 3 },
                    GeometryFill = null,
                    GeometryStroke = null
                },
                new LineSeries<double>
                {
                    Values = PressureValues,
                    Name = "압력 (목줄 압박)",
                    Fill = null,
                    Stroke = new SolidColorPaint(SKColor.Parse("#F43F5E")) { StrokeThickness = 3 },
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
                    MinStep = 1,
                    LabelsPaint = new SolidColorPaint(SKColor.Parse("#475569")),
                    SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#E2E8F0")) { StrokeThickness = 1 }
                }
            };

            YAxes = new Axis[]
            {
                new Axis
                {
                    LabelsPaint = new SolidColorPaint(SKColor.Parse("#475569")),
                    SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#E2E8F0")) { StrokeThickness = 1 }
                }
            };

            DataContext = this;

            ConnectSupabaseWebSocket();
            SetLockState(false);

            // DB에서 마지막 저장된 전원 상태 읽어 초기 UI에 반영
            _ = InitCollarPowerFromDbAsync();

            // DB 시뮬레이션 감시용 타이머 가동
            _simulationTimer = new DispatcherTimer();
            _simulationTimer.Interval = TimeSpan.FromSeconds(2);
            _simulationTimer.Tick += SimulationTimer_Tick;
            _simulationTimer.Start();
        }

        private void SetLockState(bool isAttached)
        {
            btnAc.IsEnabled = isAttached;
            btnHeater.IsEnabled = isAttached;
            btnFeeder.IsEnabled = isAttached;
            btnCollarRelief.IsEnabled = isAttached;

            if (!isAttached)
            {
                bdDogStatus.Background = _inactiveBrush;
                txtDogStatus.Text = "미착용";
                txtDogStatus.Foreground = Brushes.White;
            }
        }

        /// <summary>앱 시작 시 DB에서 마지막 저장된 전원 상태를 읽어 전원 인디케이터를 초기화합니다.</summary>
        private async Task InitCollarPowerFromDbAsync()
        {
            bool powerOn = await SupabaseService.GetCollarPowerAsync();
            Dispatcher.Invoke(() =>
            {
                if (powerOn)
                {
                    elCollarPowerState.Fill = _normalBrush;
                    dsCollarPowerGlow.Color = ((SolidColorBrush)_normalBrush).Color;
                    txtCollarPowerState.Text = "목줄 전원: ON";
                }
                else
                {
                    elCollarPowerState.Fill = _warningBrush;
                    dsCollarPowerGlow.Color = ((SolidColorBrush)_warningBrush).Color;
                    txtCollarPowerState.Text = "목줄 전원: OFF";
                }
            });
        }

        private async void ConnectSupabaseWebSocket()
        {
            string wsUrl = SupabaseService.SupabaseUrl.Replace("https://", "wss://") + "/realtime/v1/websocket?apikey=" + SupabaseService.SupabaseKey;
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
                catch { }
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

        private void UpdateCollarUI(CollarStatus status)
        {
            _lastStatus = status;

            // 목줄 전원 인디케이터 실시간 갱신
            if (status.Lamp0)
            {
                elCollarPowerState.Fill = _normalBrush;
                dsCollarPowerGlow.Color = ((SolidColorBrush)_normalBrush).Color;
                txtCollarPowerState.Text = "목줄 전원: ON";
            }
            else
            {
                elCollarPowerState.Fill = _warningBrush;
                dsCollarPowerGlow.Color = ((SolidColorBrush)_warningBrush).Color;
                txtCollarPowerState.Text = "목줄 전원: OFF";
            }

            // 1. DI0 버튼(전원)이 OFF 상태(Lamp0 = false)인 경우: 값 차단, 상태 미착용, 이벤트/값 둘 다 안 받음.
            if (!status.Lamp0)
            {
                txtValTemp.Text = "--.- ℃";
                txtValHumid.Text = "--.- %";
                txtValVibe.Text = "--- Hz";
                txtValPress.Text = "--- Pa";

                txtDogStatus.Text = "미착용";
                txtDogStatus.Foreground = Brushes.White;
                bdDogStatus.Background = _inactiveBrush;

                SetLockState(false); // 모든 버튼 비활성화
                return; // 궤적 차트 및 수신 루프 전면 차단
            }

            // 2. 전원은 ON이나, 목줄이 미착용 상태(Fiber, Proximity 중 하나라도 꺼짐)인 경우: 
            // 착용/미착용 상태만 표시하고 센서 수치는 모두 미표시 처리
            bool isAttached = status.FiberActive && status.ProximityActive;
            if (!isAttached)
            {
                txtValTemp.Text = "--.- ℃";
                txtValHumid.Text = "--.- %";
                txtValVibe.Text = "--- Hz";
                txtValPress.Text = "--- Pa";

                txtDogStatus.Text = "미착용";
                txtDogStatus.Foreground = Brushes.White;
                bdDogStatus.Background = _inactiveBrush;

                SetLockState(false); // 원격 제어 잠금
                return; // 차트 반영 및 수신 루프(경고 등) 차단
            }

            // 3. 전원 ON + 정상 착용 상태인 경우에만 비로소 정상 렌더링 및 제어 가동
            double displayedTemp = status.Temperature;
            double displayedVibe = status.Vibration;
            double displayedPress = status.Pressure;

            // 1. 더움 이벤트 감지 및 해소
            if (_forceHotActive)
            {
                displayedTemp += _tempOffset;
                displayedVibe += _vibeOffset;
                if (status.AcActive)
                {
                    _tempOffset = Math.Max(0, _tempOffset - 0.5);
                    _vibeOffset = Math.Max(0, _vibeOffset - 200);
                }

                if (_tempOffset <= 0 || displayedTemp <= 30.0)
                {
                    _forceHotActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                    _ = SupabaseService.UpdateSimulationTriggerAsync("force_hot_event", false);
                }
            }

            // 2. 추움 이벤트 감지 및 해소
            if (_forceColdActive)
            {
                displayedTemp += _tempOffset;
                displayedVibe += _vibeOffset;
                if (status.HeaterActive)
                {
                    _tempOffset = Math.Min(0, _tempOffset + 0.5);
                    _vibeOffset = Math.Max(0, _vibeOffset - 200);
                }

                if (_tempOffset >= 0 || displayedTemp >= 18.0)
                {
                    _forceColdActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                    _ = SupabaseService.UpdateSimulationTriggerAsync("force_cold_event", false);
                }
            }

            // 3. 배고픔 이벤트 감지 및 해소
            if (_forceHungryActive)
            {
                displayedVibe += _vibeOffset;
                if (status.FeederActive)
                {
                    _vibeOffset = Math.Max(0, _vibeOffset - 200);
                }

                if (_vibeOffset <= 0 || displayedVibe < 4000.0)
                {
                    _forceHungryActive = false;
                    _vibeOffset = 0;
                    _ = SupabaseService.UpdateSimulationTriggerAsync("force_hungry_event", false);
                }
            }

            // 4. 압박 이벤트 감지 및 해소 (PCST 특수 상태머신)
            if (_forcePressureActive)
            {
                displayedPress += _pressOffset;

                // 착용(1) -> 해제(0) 전이 확인 (DogStatus가 미착용이 된 경우)
                if (_pressureSeqState == 0 && status.DogStatus == "미착용")
                {
                    _pressureSeqState = 1;
                }
                // 해제(0) -> 재착용(1) 전이 확인 (DogStatus가 다시 미착용이 아니게 된 경우)
                else if (_pressureSeqState == 1 && status.DogStatus != "미착용")
                {
                    _pressureSeqState = 2;

                    // 재착용 시 압력이 여전히 높으면 팝업 노출
                    if (displayedPress >= 2000.0 && !_pressurePopupShown)
                    {
                        _pressurePopupShown = true;
                        MessageBox.Show("PCST 기계의 압력게이지를 낮춰 주시기 바랍니다.", "목줄 압박 해제 안내", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }

                // 완화 버튼 누르는 동안 오프셋 차감
                if (_isCollarReliefActive)
                {
                    _pressOffset = Math.Max(0, _pressOffset - 100);
                }

                // 해소 조건: 반드시 [재착용 완료(State 2)]이고, [표시 압력 < 2000Pa]여야 해소
                if (_pressureSeqState == 2 && displayedPress < 2000.0)
                {
                    _forcePressureActive = false;
                    _pressOffset = 0;
                    _pressureSeqState = 0;
                    _pressurePopupShown = false;
                    _ = SupabaseService.UpdateSimulationTriggerAsync("force_pressure_event", false);
                }
            }

            // UI 수치 업데이트
            txtValTemp.Text = $"{displayedTemp:F1} ℃";
            txtValHumid.Text = $"{status.Humidity:F1} %";
            txtValVibe.Text = $"{displayedVibe:F0} Hz";
            txtValPress.Text = $"{displayedPress:F0} Pa";

            // 반려견 상태 결정 오버라이드
            string displayedStatus = status.DogStatus;
            
            // 데이터 수집기의 동기화 지연으로 "미착용"이 오더라도 실제 센서가 부착되어 있으면 "정상"으로 간주
            if (isAttached && displayedStatus == "미착용")
            {
                displayedStatus = "정상";
            }

            if (_forceHotActive && displayedTemp > 30.0)
            {
                displayedStatus = "더움";
            }
            else if (_forceColdActive && displayedTemp < 18.0)
            {
                displayedStatus = "추움";
            }
            else if (_forceHungryActive && displayedVibe >= 4000.0)
            {
                displayedStatus = "배고픔";
            }
            else if (_forcePressureActive && displayedPress >= 2000.0)
            {
                displayedStatus = "압박";
            }

            txtDogStatus.Text = displayedStatus;
            switch (displayedStatus)
            {
                case "정상":
                    bdDogStatus.Background = _normalBrush;
                    break;
                case "미착용":
                    bdDogStatus.Background = _inactiveBrush;
                    break;
                case "배고픔":
                case "더움":
                case "추움":
                    bdDogStatus.Background = _hungryBrush;
                    break;
                case "압박":
                    bdDogStatus.Background = _warningBrush;
                    break;
            }
            txtDogStatus.Foreground = Brushes.White;

            // 전원이 ON이고 센서가 착용 완료("정상" 등) 상태일 때만 제어 버튼을 활성화
            SetLockState(status.DogStatus != "미착용");

            // 차트 값 추가
            VibrationValues.Add(displayedVibe);
            PressureValues.Add(displayedPress);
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

        // --- 제어 단추 클릭 이벤트 ---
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

        private void btnCollarRelief_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _isCollarReliefActive = true;
        }

        private void btnCollarRelief_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _isCollarReliefActive = false;
        }

        // --- 시뮬레이션 타이머 감시 ---
        private async void SimulationTimer_Tick(object? sender, EventArgs e)
        {
            // ① DB에서 목줄 전원 상태를 읽어 전원 인디케이터 갱신 (WebSocket 유무와 무관)
            bool dbPower = await SupabaseService.GetCollarPowerAsync();

            if (dbPower)
            {
                elCollarPowerState.Fill = _normalBrush;
                dsCollarPowerGlow.Color = ((SolidColorBrush)_normalBrush).Color;
                txtCollarPowerState.Text = "목줄 전원: ON";
            }
            else
            {
                elCollarPowerState.Fill = _warningBrush;
                dsCollarPowerGlow.Color = ((SolidColorBrush)_warningBrush).Color;
                txtCollarPowerState.Text = "목줄 전원: OFF";
            }

            // ② 전원이 OFF이면 시뮬레이션 트리거 확인 불필요
            if (!dbPower)
            {
                return;
            }

            // ③ WebSocket으로 받은 최신 상태도 없으면 트리거 확인 불필요
            if (_lastStatus == null)
            {
                return;
            }

            var triggers = await SupabaseService.GetSimulationTriggersAsync();
            if (triggers != null)
            {
                // 더움
                if (triggers.ForceHotEvent && !_forceHotActive)
                {
                    _forceHotActive = true;
                    _tempOffset = 10.0;
                    _vibeOffset = 4000.0;
                    MessageBox.Show("고온(더움) 경고 이벤트가 발생하였습니다! (온도 +10.0℃, 진동 +4000Hz)", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForceHotEvent && _forceHotActive)
                {
                    _forceHotActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                }

                // 추움
                if (triggers.ForceColdEvent && !_forceColdActive)
                {
                    _forceColdActive = true;
                    _tempOffset = -10.0;
                    _vibeOffset = 4000.0;
                    MessageBox.Show("저온(추움) 경고 이벤트가 발생하였습니다! (온도 -10.0℃, 진동 +4000Hz)", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForceColdEvent && _forceColdActive)
                {
                    _forceColdActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                }

                // 배고픔
                if (triggers.ForceHungryEvent && !_forceHungryActive)
                {
                    _forceHungryActive = true;
                    _vibeOffset = 4000.0;
                    MessageBox.Show("배고픔 경고 이벤트가 발생하였습니다! (진동 +4000Hz)", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForceHungryEvent && _forceHungryActive)
                {
                    _forceHungryActive = false;
                    _vibeOffset = 0;
                }

                // 압박
                if (triggers.ForcePressureEvent && !_forcePressureActive)
                {
                    _forcePressureActive = true;
                    _pressOffset = 2000.0;
                    _pressureSeqState = 0; // 초기 상태
                    _pressurePopupShown = false;
                    MessageBox.Show("목줄 압박 이벤트가 발생하였습니다! (압력 +2000Pa)\n\n이벤트 해소를 위해 목줄을 뗐다(해제)가 다시 착용해 주시기 바랍니다.", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForcePressureEvent && _forcePressureActive)
                {
                    _forcePressureActive = false;
                    _pressOffset = 0;
                    _pressureSeqState = 0;
                    _pressurePopupShown = false;
                }
            }
        }

        private void btnLogout_Click(object sender, RoutedEventArgs e)
        {
            _simulationTimer?.Stop();
            _wsCts?.Cancel();
            _webSocket?.Dispose();

            MainWindow loginWindow = new MainWindow();
            loginWindow.Show();
            this.Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _simulationTimer?.Stop();
            _wsCts?.Cancel();
            _webSocket?.Dispose();
            base.OnClosed(e);
        }
    }
}
