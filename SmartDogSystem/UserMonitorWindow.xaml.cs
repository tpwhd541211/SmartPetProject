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
using System.Windows.Controls;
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

        private DateTime _hotResolvedTime = DateTime.MinValue;
        private DateTime _coldResolvedTime = DateTime.MinValue;
        private DateTime _hungryResolvedTime = DateTime.MinValue;

        private double _tempOffset = 0.0;
        private double _vibeOffset = 0.0;

        // 동적 상한값 변수
        private double _tempHotThreshold = 30.0;
        private double _tempColdThreshold = 18.0;
        private double _vibeMaxThreshold = 4000.0;
        private double _pressMaxThreshold = 2000.0;

        // 압력 감지 상태 머신 변수
        private int _pressureSeqState = 0; // 0: 대기/착용, 1: 해제감지, 2: 재착용감지 및 대기
        private bool _pressurePopupShown = false;

        private CollarStatus? _lastStatus = null;

        private bool _isAcOn = false;
        private bool _isHeaterOn = false;
        private bool _isFeederOn = false;

        private DispatcherTimer? _simulationTimer;

        public ObservableCollection<double> VibrationValues { get; set; } = new ObservableCollection<double>();
        public ObservableCollection<double> PressureValues { get; set; } = new ObservableCollection<double>();
        public ISeries[] ChartSeries { get; set; }
        public Axis[] XAxes { get; set; }
        public Axis[] YAxes { get; set; }

        private Pet? _currentPet = null;
        private Device? _currentDevice = null;
        private bool _isConnectingWs = false;

        // 프리미엄 기능용 변수
        private double _batteryLevel = 98.4;
        private int _rssi = -65;
        private Random _random = new Random();
        private DateTime? _lastFeedingTime = null;
        private List<EventLogItem> _allLogs = new List<EventLogItem>();
        private double _tempSum = 0;
        private int _tempCount = 0;

        public UserMonitorWindow(UserProfile userProfile)
        {
            InitializeComponent();
            _profile = userProfile;

            txtUserInfo.Text = $"{_profile.Name} 보호자님";
            txtDogName.Text = "반려동물 로딩 중...";

            if (_profile.Role == "관리자" || _profile.Role == "관리자(어드민)")
            {
                btnAdminSettings.Visibility = Visibility.Visible;
            }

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
            SetLockState(false);

            // DB에서 펫 정보 불러오기 시작
            _ = LoadPetsAndInitializeAsync();

            // DB 시뮬레이션 감시용 타이머 가동
            _simulationTimer = new DispatcherTimer();
            _simulationTimer.Interval = TimeSpan.FromSeconds(2);
            _simulationTimer.Tick += SimulationTimer_Tick;
            _simulationTimer.Start();
        }

        private async Task LoadPetsAndInitializeAsync()
        {
            try
            {
                var pets = await SupabaseService.GetPetsByOwnerAsync(_profile.Id);
                Dispatcher.Invoke(() =>
                {
                    cbPetSelection.ItemsSource = pets;
                    if (pets != null && pets.Count > 0)
                    {
                        cbPetSelection.SelectedIndex = 0;
                    }
                    else
                    {
                        txtDogName.Text = "등록된 반려동물이 없습니다.";
                        txtDogStatus.Text = "장비 없음";
                    }
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"반려동물 목록을 불러오지 못했습니다: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void cbPetSelection_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (cbPetSelection.SelectedItem is Pet selectedPet)
            {
                _currentPet = selectedPet;
                txtDogName.Text = $"{selectedPet.Name} ({selectedPet.Species})";

                // 기존 소켓 연결이 있는 경우 명확하게 Close 처리
                if (_webSocket != null && _webSocket.State == WebSocketState.Open)
                {
                    try
                    {
                        _ = _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Switching Pet", CancellationToken.None);
                    }
                    catch { }
                }
                _wsCts?.Cancel();
                _webSocket?.Dispose();
                _webSocket = null;
                _isWsConnected = false;

                // 개별 펫 상태 정보 및 차트 데이터 완벽 초기화
                _forceHotActive = false;
                _forceColdActive = false;
                _forceHungryActive = false;
                _hotResolvedTime = DateTime.MinValue;
                _coldResolvedTime = DateTime.MinValue;
                _hungryResolvedTime = DateTime.MinValue;
                _tempOffset = 0.0;
                _vibeOffset = 0.0;
                _pressureSeqState = 0;
                _pressurePopupShown = false;
                _lastStatus = null;
                _isAcOn = false;
                _isHeaterOn = false;
                _isFeederOn = false;

                // 프리미엄 기능 리셋
                _batteryLevel = 98.4;
                _rssi = -65;
                _lastFeedingTime = null;
                _tempSum = 0;
                _tempCount = 0;
                _allLogs.Clear();

                Dispatcher.Invoke(() =>
                {
                    btnAc.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    btnAc.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    btnHeater.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    btnHeater.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    btnFeeder.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    btnFeeder.ClearValue(System.Windows.Controls.Control.ForegroundProperty);

                    txtCollarBattery.Text = "🔋 배터리: --%";
                    txtCollarRssi.Text = "📶 신호: --";
                    pbStress.Value = 0;
                    txtStressScore.Text = "--%";
                    txtStressStatus.Text = "상태: --";
                    txtAcState.Text = "대기 중";
                    txtHeaterState.Text = "대기 중";
                    txtLastFeedingTime.Text = "없음";
                    txtSummaryFeedCount.Text = "0회";
                    txtSummaryAlertCount.Text = "0회";
                    txtSummaryAvgTemp.Text = "--.- ℃";

                    VibrationValues.Clear();
                    PressureValues.Clear();
                });

                elWsState.Fill = _warningBrush;
                txtWsState.Text = "장비 연동 조회 중...";

                // 선택된 펫의 현재 활성화된 실제 장비 로드
                var device = await SupabaseService.GetActiveDeviceForPetAsync(selectedPet.Id);
                _currentDevice = device;

                if (device != null)
                {
                    txtDogStatus.Text = "장비 연동됨 (전원 확인 중)";
                    // DB에서 장비 전원 상태 로드
                    await InitCollarPowerFromDbAsync(device.Id);
                    // 장비의 채널로 웹소켓 연결 시도
                    ConnectSupabaseWebSocket(device.Id);
                }
                else
                {
                    txtDogStatus.Text = "연동된 장비 없음";
                    txtCollarPowerState.Text = "목줄 전원: --";
                    elCollarPowerState.Fill = _inactiveBrush;
                    SetLockState(false);
                }

                // 오늘의 요약 정보 및 데이터 로드
                LoadUserEventLogs();
            }
        }

        private void SetLockState(bool isAttached)
        {
            btnAc.IsEnabled = isAttached;
            btnHeater.IsEnabled = isAttached;
            btnFeeder.IsEnabled = isAttached;

            if (!isAttached)
            {
                bdDogStatus.Background = _inactiveBrush;
                txtDogStatus.Foreground = Brushes.White;
            }
        }

        /// <summary>앱 시작 시 DB에서 마지막 저장된 전원 및 착용 상태를 읽어 초기화합니다.</summary>
        private async Task InitCollarPowerFromDbAsync(long deviceId)
        {
            bool powerOn = await SupabaseService.GetCollarPowerAsync(deviceId);
            bool isWearing = await SupabaseService.GetCollarWearingStatusAsync(deviceId);
            Dispatcher.Invoke(() =>
            {
                if (powerOn)
                {
                    elCollarPowerState.Fill = _normalBrush;
                    dsCollarPowerGlow.Color = ((SolidColorBrush)_normalBrush).Color;
                    txtCollarPowerState.Text = "목줄 전원: ON";
                    
                    if (isWearing)
                    {
                        txtDogStatus.Text = "정상";
                        bdDogStatus.Background = _normalBrush;
                    }
                    else
                    {
                        txtDogStatus.Text = "미착용 (센서 떨어짐)";
                        bdDogStatus.Background = _inactiveBrush;
                    }
                }
                else
                {
                    elCollarPowerState.Fill = _warningBrush;
                    dsCollarPowerGlow.Color = ((SolidColorBrush)_warningBrush).Color;
                    txtCollarPowerState.Text = "목줄 전원: OFF";
                    
                    txtDogStatus.Text = "미착용 (전원 OFF)";
                    bdDogStatus.Background = _inactiveBrush;
                }
            });
        }

        private async void ConnectSupabaseWebSocket(long deviceId)
        {
            if (_isConnectingWs) return;
            _isConnectingWs = true;

            string wsUrl = SupabaseService.SupabaseUrl.Replace("https://", "wss://") + "/realtime/v1/websocket?apikey=" + SupabaseService.SupabaseKey;
            var ws = new ClientWebSocket();
            var cts = new CancellationTokenSource();
            _webSocket = ws;
            _wsCts = cts;

            try
            {
                await ws.ConnectAsync(new Uri(wsUrl), cts.Token);
                _isWsConnected = true;

                elWsState.Fill = _normalBrush;
                txtWsState.Text = $"수집기 연결: 기기 {deviceId} 온라인";

                await SendWsMessageAsync(ws, cts.Token, "phoenix", "phx_join", new { });
                await SendWsMessageAsync(ws, cts.Token, $"realtime:device-{deviceId}", "phx_join", new { config = new { broadcast = new { self = true } } });

                _ = StartWsHeartbeatLoopAsync(ws, cts);
                _ = ListenWsMessagesLoopAsync(deviceId, ws, cts);
            }
            catch (Exception ex)
            {
                _isWsConnected = false;
                elWsState.Fill = _warningBrush;
                txtWsState.Text = "수집기 연결: 통신 오류";
                Console.WriteLine($"WebSocket Connection Fail: {ex.Message}");
            }
            finally
            {
                _isConnectingWs = false;
            }
        }

        private async Task SendWsMessageAsync(ClientWebSocket ws, CancellationToken token, string topic, string eventName, object payload)
        {
            if (ws == null || ws.State != WebSocketState.Open) return;

            var msg = new
            {
                topic = topic,
                @event = eventName,
                payload = payload,
                @ref = _wsRef++.ToString()
            };

            string json = JsonSerializer.Serialize(msg);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
        }

        private async Task SendWsMessageAsync(string topic, string eventName, object payload)
        {
            if (_webSocket == null || _webSocket.State != WebSocketState.Open) return;

            var msg = new
            {
                topic = topic,
                @event = eventName,
                payload = payload,
                @ref = _wsRef++.ToString()
            };

            string json = JsonSerializer.Serialize(msg);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _wsCts!.Token);
        }

        private async Task StartWsHeartbeatLoopAsync(ClientWebSocket ws, CancellationTokenSource cts)
        {
            while (!cts.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                try
                {
                    await SendWsMessageAsync(ws, cts.Token, "phoenix", "heartbeat", new { });
                }
                catch { }
                try
                {
                    await Task.Delay(30000, cts.Token);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }
        }

        private async Task ListenWsMessagesLoopAsync(long deviceId, ClientWebSocket ws, CancellationTokenSource cts)
        {
            var buffer = new byte[8192];
            while (!cts.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                try
                {
                    var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        ParseRealtimeMessage(json);
                    }
                    else if (result.MessageType == WebSocketMessageType.Close)
                    {
                        break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"WebSocket Receive Error: {ex.Message}");
                    break;
                }
            }

            if (cts.IsCancellationRequested)
            {
                return; // 재접속 없이 스레드 정상 종료
            }

            // 통신 에러 등으로 끊겼는데, 사용자가 여전히 이 기기를 보고 있는 경우에만 재접속 시도
            if (_currentDevice != null && _currentDevice.Id == deviceId)
            {
                _isWsConnected = false;
                Dispatcher.Invoke(() =>
                {
                    elWsState.Fill = _warningBrush;
                    txtWsState.Text = "수집기 연결: 오프라인 (재시도 중)";
                });
                await Task.Delay(5000);

                if (_currentDevice != null && _currentDevice.Id == deviceId && !cts.IsCancellationRequested)
                {
                    ConnectSupabaseWebSocket(deviceId);
                }
            }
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
                Dispatcher.Invoke(() => {
                    txtWsState.Text = $"Parse Error: {ex.Message}";
                    txtWsState.Foreground = _warningBrush;
                });
                Console.WriteLine($"Parse error: {ex.Message}");
            }
        }

        private void UpdateCollarUI(CollarStatus status)
        {
            _lastStatus = status;
            string signalStrength = "좋음";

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

                txtDogStatus.Text = "미착용 (전원 OFF)";
                txtDogStatus.Foreground = Brushes.White;
                bdDogStatus.Background = _inactiveBrush;

                // 프리미엄 UI 리셋
                txtCollarBattery.Text = "🔋 배터리: --%";
                txtCollarRssi.Text = "📶 신호: --";
                pbStress.Value = 0;
                txtStressScore.Text = "--%";
                txtStressStatus.Text = "상태: --";
                txtAcState.Text = "대기 중";
                txtAcState.Foreground = (Brush)new BrushConverter().ConvertFrom("#475569");
                txtHeaterState.Text = "대기 중";
                txtHeaterState.Foreground = (Brush)new BrushConverter().ConvertFrom("#475569");

                SetLockState(false); // 모든 버튼 비활성화
                return; // 궤적 차트 및 수신 루프 전면 차단
            }

            // 2. 전원은 ON이나, 목줄이 미착용 상태(Fiber, Proximity 중 하나라도 꺼짐)인 경우: 
            // 착용/미착용 상태만 표시하고 센서 수치는 모두 미표시 처리
            bool isAttached = status.FiberActive && status.ProximityActive;
            if (!isAttached)
            {
                // 압박 이벤트 중 해제(1) 상태로 전이
                if (_pressurePopupShown && _pressureSeqState == 0)
                {
                    _pressureSeqState = 1;
                }
                txtValTemp.Text = "--.- ℃";
                txtValHumid.Text = "--.- %";
                txtValVibe.Text = "--- Hz";
                txtValPress.Text = "--- Pa";

                txtDogStatus.Text = "미착용 (센서 떨어짐)";
                txtDogStatus.Foreground = Brushes.White;
                bdDogStatus.Background = _inactiveBrush;

                // 미착용 상태여도 전원은 켜져 있으므로 배터리/신호 세기는 계속 표시 및 시뮬레이션
                _rssi = _random.Next(-72, -58);
                signalStrength = "좋음";
                if (_rssi >= -60) signalStrength = "매우 좋음";
                else if (_rssi < -70) signalStrength = "보통";
                txtCollarRssi.Text = $"📶 신호: {signalStrength} ({_rssi} dBm)";

                _batteryLevel = Math.Max(0.0, _batteryLevel - 0.01);
                txtCollarBattery.Text = $"🔋 배터리: {_batteryLevel:F1}%";

                // 스트레스 및 제어 정보 리셋
                pbStress.Value = 0;
                txtStressScore.Text = "--%";
                txtStressStatus.Text = "상태: 미착용";
                txtAcState.Text = "대기 중";
                txtAcState.Foreground = (Brush)new BrushConverter().ConvertFrom("#475569");
                txtHeaterState.Text = "대기 중";
                txtHeaterState.Foreground = (Brush)new BrushConverter().ConvertFrom("#475569");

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

                if (_tempOffset <= 0 || displayedTemp <= _tempHotThreshold)
                {
                    _forceHotActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                    if (_currentDevice != null)
                    {
                        _ = SupabaseService.UpdateSimulationTriggerAsync(_currentDevice.Id, "force_hot_event", false);
                    }
                    _hotResolvedTime = DateTime.Now;

                    if (_isAcOn)
                    {
                        _isAcOn = false;
                        _ = SendControlBroadcastAsync(_isAcOn, _isHeaterOn, _isFeederOn);
                        
                        btnAc.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                        btnAc.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    }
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

                if (_tempOffset >= 0 || displayedTemp >= _tempColdThreshold)
                {
                    _forceColdActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                    if (_currentDevice != null)
                    {
                        _ = SupabaseService.UpdateSimulationTriggerAsync(_currentDevice.Id, "force_cold_event", false);
                    }
                    _coldResolvedTime = DateTime.Now;

                    if (_isHeaterOn)
                    {
                        _isHeaterOn = false;
                        _ = SendControlBroadcastAsync(_isAcOn, _isHeaterOn, _isFeederOn);
                        
                        btnHeater.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                        btnHeater.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    }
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

                if (_vibeOffset <= 0 || displayedVibe <= 500)
                {
                    _forceHungryActive = false;
                    _vibeOffset = 0;
                    if (_currentDevice != null)
                    {
                        _ = SupabaseService.UpdateSimulationTriggerAsync(_currentDevice.Id, "force_hungry_event", false);
                    }
                    _hungryResolvedTime = DateTime.Now;

                    if (_isFeederOn)
                    {
                        _isFeederOn = false;
                        _ = SendControlBroadcastAsync(_isAcOn, _isHeaterOn, _isFeederOn);
                        
                        btnFeeder.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                        btnFeeder.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    }
                }
            }

            // 4. 압박 이벤트 감지 및 해소 (PCST 특수 상태머신 - 물리 센서 기반)
            if (status.DogStatus == "압박" || _pressurePopupShown)
            {
                if (!_pressurePopupShown)
                {
                    _pressurePopupShown = true;
                    MessageBox.Show("목줄 압박 이벤트가 발생하였습니다! (압력 2000Pa 이상)\n\n이벤트 해소를 위해 목줄을 뗐다(해제)가 다시 착용해 주시기 바랍니다.", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                // 착용 상태이므로, 만약 해제(1) 상태였다면 재착용(2)으로 전이
                if (_pressureSeqState == 1)
                {
                    _pressureSeqState = 2;

                    // 재착용 시 압력이 여전히 높으면 팝업 다시 노출
                    if (status.Pressure >= _pressMaxThreshold)
                    {
                        MessageBox.Show("PCST 기계의 압력게이지를 낮춰 주시기 바랍니다.", "목줄 압박 해제 안내", MessageBoxButton.OK, MessageBoxImage.Warning);
                        _pressureSeqState = 0; // 다시 해제부터 하도록 초기화
                    }
                }

                // 해소 조건: 반드시 [재착용 완료(State 2)]이고, [표시 압력 < _pressMaxThreshold]여야 해소
                if (_pressureSeqState == 2 && displayedPress < _pressMaxThreshold)
                {
                    _pressureSeqState = 0;
                    _pressurePopupShown = false;
                }
            }

            // UI 수치 업데이트
            txtValTemp.Text = $"{displayedTemp:F1} ℃";
            txtValHumid.Text = $"{status.Humidity:F1} %";
            txtValVibe.Text = $"{displayedVibe:F0} Hz";
            txtValPress.Text = $"{displayedPress:F0} Pa";

            // 🔋 배터리 소모 및 📶 신호 세기 시뮬레이션
            _rssi = _random.Next(-72, -58);
            signalStrength = "좋음";
            if (_rssi >= -60) signalStrength = "매우 좋음";
            else if (_rssi < -70) signalStrength = "보통";
            txtCollarRssi.Text = $"📶 신호: {signalStrength} ({_rssi} dBm)";

            // 원격제어가 켜져있으면 배터리가 더 빨리 닳음
            double discharge = 0.01;
            if (status.AcActive || status.HeaterActive) discharge += 0.04;
            if (status.FeederActive) discharge += 0.1;
            _batteryLevel = Math.Max(0.0, _batteryLevel - discharge);
            txtCollarBattery.Text = $"🔋 배터리: {_batteryLevel:F1}%";

            // 🩺 스트레스 지수 연산 (진동, 압력, 온도 편차)
            double stressScore = 12.0; // 기본 스트레스 지수
            if (displayedVibe > 500)
            {
                stressScore += ((displayedVibe - 500) / _vibeMaxThreshold) * 40.0;
            }
            if (displayedPress > 200)
            {
                stressScore += ((displayedPress - 200) / _pressMaxThreshold) * 40.0;
            }
            if (displayedTemp > _tempHotThreshold)
            {
                stressScore += Math.Min(20.0, (displayedTemp - _tempHotThreshold) * 4.0);
            }
            else if (displayedTemp < _tempColdThreshold)
            {
                stressScore += Math.Min(20.0, (_tempColdThreshold - displayedTemp) * 4.0);
            }
            stressScore = Math.Min(100.0, Math.Max(0.0, stressScore));
            pbStress.Value = stressScore;
            txtStressScore.Text = $"{stressScore:F0}%";

            if (stressScore < 30)
            {
                txtStressStatus.Text = "상태: 안정";
                pbStress.Foreground = _normalBrush;
            }
            else if (stressScore < 60)
            {
                txtStressStatus.Text = "상태: 보통";
                pbStress.Foreground = _hungryBrush;
            }
            else
            {
                txtStressStatus.Text = "상태: 불안";
                pbStress.Foreground = _warningBrush;
            }

            // ⚙️ 원격 제어 실시간 작동 텍스트 갱신
            txtAcState.Text = status.AcActive ? "가동 중 (냉방)" : "대기 중";
            txtAcState.Foreground = status.AcActive ? (Brush)new BrushConverter().ConvertFrom("#6366F1") : (Brush)new BrushConverter().ConvertFrom("#475569");

            txtHeaterState.Text = status.HeaterActive ? "가동 중 (온열)" : "대기 중";
            txtHeaterState.Foreground = status.HeaterActive ? (Brush)new BrushConverter().ConvertFrom("#EF4444") : (Brush)new BrushConverter().ConvertFrom("#475569");

            if (status.FeederActive)
            {
                _lastFeedingTime = DateTime.Now;
            }
            txtLastFeedingTime.Text = _lastFeedingTime.HasValue ? _lastFeedingTime.Value.ToString("HH:mm:ss") : "없음";

            // 📊 피부 온도 평균 수치 누적 계산 및 갱신
            _tempSum += displayedTemp;
            _tempCount++;
            txtSummaryAvgTemp.Text = $"{(_tempSum / _tempCount):F1} ℃";

            // 🏷️ 실시간 임계값 가이드 라벨 갱신
            txtGuideTemp.Text = $"정상: {_tempColdThreshold:F1}℃ ~ {_tempHotThreshold:F1}℃";
            txtGuideVibe.Text = $"정상: {_vibeMaxThreshold:F0}Hz 이하";
            txtGuidePress.Text = $"정상: {_pressMaxThreshold:F0}Pa 이하";

            // 반려견 상태 결정 및 다중 결합 오버라이드
            string displayedStatus = "";
            
            if (!status.Lamp0)
            {
                displayedStatus = "미착용 (전원 OFF)";
            }
            else if (!isAttached)
            {
                displayedStatus = "미착용 (센서 떨어짐)";
            }
            else
            {
                var activeStatuses = new List<string>();
                bool isPressure = _pressurePopupShown || status.DogStatus == "압박";
                bool isHot = (_forceHotActive && displayedTemp > 30.0) || status.DogStatus == "더움";
                bool isCold = (_forceColdActive && displayedTemp < 18.0) || status.DogStatus == "추움";
                bool isHungry = (_forceHungryActive && displayedVibe >= 4000.0) || status.DogStatus == "배고픔";

                if (isPressure) activeStatuses.Add("압박");
                if (isHot) activeStatuses.Add("더움");
                if (isCold) activeStatuses.Add("추움");
                if (isHungry) activeStatuses.Add("배고픔");

                if (activeStatuses.Any())
                {
                    displayedStatus = string.Join(", ", activeStatuses);
                }
                else
                {
                    displayedStatus = "정상";
                }
            }

            txtDogStatus.Text = displayedStatus;

            // 위험도별 배경색 매핑 (압박 > 더움/추움/배고픔 > 정상 > 미착용 순)
            if (displayedStatus.Contains("미착용"))
            {
                bdDogStatus.Background = _inactiveBrush;
            }
            else if (displayedStatus.Contains("압박"))
            {
                bdDogStatus.Background = _warningBrush;
            }
            else if (displayedStatus.Contains("더움") || displayedStatus.Contains("추움") || displayedStatus.Contains("배고픔"))
            {
                bdDogStatus.Background = _hungryBrush;
            }
            else
            {
                bdDogStatus.Background = _normalBrush;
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
            if (_currentDevice == null) return;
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
                await SendWsMessageAsync($"realtime:device-{_currentDevice.Id}", "broadcast", payload);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Broadcast control error: {ex.Message}");
            }
        }

        // --- 제어 단추 클릭 이벤트 ---
        private async void btnAc_Click(object sender, RoutedEventArgs e)
        {
            if (_forceHotActive)
            {
                if (_isAcOn) return; // 이미 동작 중이면 무시
                
                _isAcOn = true;
                btnAc.Background = _normalBrush;
                btnAc.Foreground = Brushes.White;
                await SendControlBroadcastAsync(_isAcOn, _isHeaterOn, _isFeederOn);
            }
            else
            {
                // 원샷 동작
                btnAc.Background = _normalBrush;
                btnAc.Foreground = Brushes.White;
                await SendControlBroadcastAsync(true, _isHeaterOn, _isFeederOn);
                
                await Task.Delay(200);
                
                btnAc.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                btnAc.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                await SendControlBroadcastAsync(false, _isHeaterOn, _isFeederOn);
            }
        }

        private async void btnHeater_Click(object sender, RoutedEventArgs e)
        {
            if (_forceColdActive)
            {
                if (_isHeaterOn) return;
                
                _isHeaterOn = true;
                btnHeater.Background = _normalBrush;
                btnHeater.Foreground = Brushes.White;
                await SendControlBroadcastAsync(_isAcOn, _isHeaterOn, _isFeederOn);
            }
            else
            {
                // 원샷 동작
                btnHeater.Background = _normalBrush;
                btnHeater.Foreground = Brushes.White;
                await SendControlBroadcastAsync(_isAcOn, true, _isFeederOn);
                
                await Task.Delay(200);
                
                btnHeater.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                btnHeater.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                await SendControlBroadcastAsync(_isAcOn, false, _isFeederOn);
            }
        }

        private async void btnFeeder_Click(object sender, RoutedEventArgs e)
        {
            if (_forceHungryActive)
            {
                if (_isFeederOn) return;
                
                _isFeederOn = true;
                btnFeeder.Background = _normalBrush;
                btnFeeder.Foreground = Brushes.White;
                await SendControlBroadcastAsync(_isAcOn, _isHeaterOn, _isFeederOn);
            }
            else
            {
                // 원샷 동작
                btnFeeder.Background = _normalBrush;
                btnFeeder.Foreground = Brushes.White;
                await SendControlBroadcastAsync(_isAcOn, _isHeaterOn, true);
                
                await Task.Delay(200);
                
                btnFeeder.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                btnFeeder.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                await SendControlBroadcastAsync(_isAcOn, _isHeaterOn, false);
            }
        }

        // --- 시뮬레이션 타이머 감시 ---
        private async void SimulationTimer_Tick(object? sender, EventArgs e)
        {
            if (_currentDevice == null) return;
            long deviceId = _currentDevice.Id;

            // ① DB에서 목줄 전원 상태를 항상 읽어와 UI를 안전하게 동기화합니다.
            // (기존의 DB 리셋 버그가 PATCH 방식으로 해결되었으므로, DB 값을 직접 신뢰하는 것이 가장 확실합니다.)
            bool dbPower = await SupabaseService.GetCollarPowerAsync(deviceId);
            
            Dispatcher.Invoke(() =>
            {
                if (dbPower)
                {
                    // 불필요한 UI 리액션 및 깜빡임 방지를 위해 상태가 달라졌을 때만 갱신
                    if (txtCollarPowerState.Text != "목줄 전원: ON")
                    {
                        elCollarPowerState.Fill = _normalBrush;
                        dsCollarPowerGlow.Color = ((SolidColorBrush)_normalBrush).Color;
                        txtCollarPowerState.Text = "목줄 전원: ON";
                    }
                }
                else
                {
                    if (txtCollarPowerState.Text != "목줄 전원: OFF")
                    {
                        elCollarPowerState.Fill = _warningBrush;
                        dsCollarPowerGlow.Color = ((SolidColorBrush)_warningBrush).Color;
                        txtCollarPowerState.Text = "목줄 전원: OFF";

                        // 전원이 꺼진 경우 UI 센서 값 및 반려견 상태 화면 초기화
                        txtValTemp.Text = "--.- ℃";
                        txtValHumid.Text = "--.- %";
                        txtValVibe.Text = "--- Hz";
                        txtValPress.Text = "--- Pa";

                        txtDogStatus.Text = "미착용 (전원 OFF)";
                        txtDogStatus.Foreground = Brushes.White;
                        bdDogStatus.Background = _inactiveBrush;

                        SetLockState(false);
                    }
                }
            });

            // ② 전원이 OFF 상태이면 시뮬레이션 트리거 확인 불필요
            if (!dbPower)
            {
                return;
            }

            // ③ 웹소켓으로부터 첫 실시간 데이터가 들어오기 전이면 트리거 확인 대기
            if (_lastStatus == null)
            {
                return;
            }

            // ④ 센서 미착용 상태면 트리거 확인 불필요
            if (_lastStatus.DogStatus == "미착용")
            {
                return;
            }

            // 어드민 설정 가져오기
            var adminSettings = await SupabaseService.GetAdminSettingsAsync(deviceId);
            if (adminSettings != null)
            {
                _tempHotThreshold = adminSettings.TempHot;
                _tempColdThreshold = adminSettings.TempCold;
                _vibeMaxThreshold = adminSettings.VibeMax;
                _pressMaxThreshold = adminSettings.PressMax;
            }

            var triggers = await SupabaseService.GetSimulationTriggersAsync(deviceId);
            if (triggers != null)
            {
                // 더움
                if (triggers.ForceHotEvent && !_forceHotActive && (DateTime.Now - _hotResolvedTime).TotalSeconds > 5)
                {
                    _forceHotActive = true;
                    _tempOffset = 10.0;
                    _vibeOffset = _vibeMaxThreshold;
                    MessageBox.Show($"고온(더움) 경고 이벤트가 발생하였습니다! (온도 +10.0℃, 진동 +{_vibeMaxThreshold}Hz)", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForceHotEvent && _forceHotActive)
                {
                    _forceHotActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                }

                // 추움
                if (triggers.ForceColdEvent && !_forceColdActive && (DateTime.Now - _coldResolvedTime).TotalSeconds > 5)
                {
                    _forceColdActive = true;
                    _tempOffset = -10.0;
                    _vibeOffset = _vibeMaxThreshold;
                    MessageBox.Show($"저온(추움) 경고 이벤트가 발생하였습니다! (온도 -10.0℃, 진동 +{_vibeMaxThreshold}Hz)", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForceColdEvent && _forceColdActive)
                {
                    _forceColdActive = false;
                    _tempOffset = 0;
                    _vibeOffset = 0;
                }

                // 배고픔
                if (triggers.ForceHungryEvent && !_forceHungryActive && (DateTime.Now - _hungryResolvedTime).TotalSeconds > 5)
                {
                    _forceHungryActive = true;
                    _vibeOffset = _vibeMaxThreshold;
                    MessageBox.Show($"배고픔 경고 이벤트가 발생하였습니다! (진동 +{_vibeMaxThreshold}Hz)", "이벤트 감지", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else if (!triggers.ForceHungryEvent && _forceHungryActive)
                {
                    _forceHungryActive = false;
                    _vibeOffset = 0;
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

        private void btnAdminSettings_Click(object sender, RoutedEventArgs e)
        {
            if (_currentDevice == null)
            {
                MessageBox.Show("연동된 장비가 없어 설정을 변경할 수 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AdminSettingsWindow settingsWindow = new AdminSettingsWindow(_currentDevice.Id);
            settingsWindow.Owner = this;
            settingsWindow.ShowDialog();
        }

        private void btnAddPet_Click(object sender, RoutedEventArgs e)
        {
            AddPetWindow addPetWindow = new AddPetWindow(_profile.Id);
            addPetWindow.Owner = this;
            if (addPetWindow.ShowDialog() == true)
            {
                _ = LoadPetsAndInitializeAsync();
            }
        }

        private async void btnDeletePet_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPet == null)
            {
                MessageBox.Show("삭제할 반려동물을 선택해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show($"정말로 '{_currentPet.Name}' 반려동물 정보를 완전히 삭제하시겠습니까?\n(연동되어 있던 목줄 기기도 자동으로 등록 해제 처리됩니다.)", "반려동물 삭제 경고", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                btnDeletePet.IsEnabled = false;
                bool success = await SupabaseService.DeletePetAsync(_currentPet.Id);
                if (success)
                {
                    MessageBox.Show("반려동물 정보가 성공적으로 삭제되었습니다.", "삭제 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadPetsAndInitializeAsync();
                }
                else
                {
                    MessageBox.Show("반려동물 삭제 처리 중 오류가 발생했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                btnDeletePet.IsEnabled = true;
            }
        }

        private void btnManageDevice_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPet == null)
            {
                MessageBox.Show("장비를 관리할 반려동물을 먼저 선택해 주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ManageDeviceWindow manageWindow = new ManageDeviceWindow(_currentPet);
            manageWindow.Owner = this;
            if (manageWindow.ShowDialog() == true)
            {
                // 장비 연동이 변경되었을 수 있으므로 펫 선택 변경 처리를 수동으로 트리거
                cbPetSelection_SelectionChanged(cbPetSelection, null!);
            }
        }

        private void tcMain_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // TabControl 자체의 변경인 경우에만 처리 (내부 ComboBox 등의 SelectionChanged 버블링 차단)
            if (e.Source is TabControl tc && tc.SelectedIndex == 1)
            {
                LoadUserEventLogs();
            }
        }

        private void btnRefreshUserLogs_Click(object sender, RoutedEventArgs e)
        {
            LoadUserEventLogs();
        }

        private async void LoadUserEventLogs()
        {
            if (_currentPet == null)
            {
                _allLogs.Clear();
                Dispatcher.Invoke(() =>
                {
                    dgUserEventLogs.ItemsSource = null;
                });
                return;
            }

            try
            {
                var logs = await SupabaseService.GetEventLogsByPetAsync(_currentPet.Id);
                _allLogs = logs ?? new List<EventLogItem>();

                // 오늘 하루 통계 집계 (사료 배급 횟수, 이상 징후 발생 횟수)
                DateTime today = DateTime.Today;
                int todayFeedCount = 0;
                int todayAlertCount = 0;

                foreach (var log in _allLogs)
                {
                    if (DateTime.TryParse(log.CreatedAt, out DateTime logTime))
                    {
                        if (logTime.ToLocalTime().Date == today)
                        {
                            string name = log.EventName ?? "";
                            if (name.Contains("사료") || name.Contains("급식") || name.Contains("피더"))
                            {
                                todayFeedCount++;
                            }
                            else if (name.Contains("압박") || name.Contains("더움") || name.Contains("추움") || name.Contains("배고픔") || name.Contains("경고") || name.Contains("이상"))
                            {
                                todayAlertCount++;
                            }
                        }
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    // 오늘의 요약 카드 반영
                    txtSummaryFeedCount.Text = $"{todayFeedCount}회";
                    txtSummaryAlertCount.Text = $"{todayAlertCount}회";

                    // 필터 적용하여 그리드 갱신
                    ApplyLogFilter();
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"사용자 로그 로드 실패: {ex.Message}");
            }
        }

        private void rbFilter_Checked(object sender, RoutedEventArgs e)
        {
            ApplyLogFilter();
        }

        private void ApplyLogFilter()
        {
            if (dgUserEventLogs == null || _allLogs == null) return;

            if (rbFilterAll.IsChecked == true)
            {
                dgUserEventLogs.ItemsSource = _allLogs;
            }
            else if (rbFilterPressure.IsChecked == true)
            {
                var filtered = new List<EventLogItem>();
                foreach (var log in _allLogs)
                {
                    if ((log.EventName ?? "").Contains("압박"))
                    {
                        filtered.Add(log);
                    }
                }
                dgUserEventLogs.ItemsSource = filtered;
            }
            else if (rbFilterTemp.IsChecked == true)
            {
                var filtered = new List<EventLogItem>();
                foreach (var log in _allLogs)
                {
                    string name = log.EventName ?? "";
                    if (name.Contains("더움") || name.Contains("추움") || name.Contains("고온") || name.Contains("저온") || name.Contains("온도"))
                    {
                        filtered.Add(log);
                    }
                }
                dgUserEventLogs.ItemsSource = filtered;
            }
            else if (rbFilterHungry.IsChecked == true)
            {
                var filtered = new List<EventLogItem>();
                foreach (var log in _allLogs)
                {
                    if ((log.EventName ?? "").Contains("배고픔"))
                    {
                        filtered.Add(log);
                    }
                }
                dgUserEventLogs.ItemsSource = filtered;
            }
        }

        private void btnShowHistory_Click(object sender, RoutedEventArgs e)
        {
            long petId = _currentPet?.Id ?? 0;
            HistoryChartWindow historyWindow = new HistoryChartWindow(_profile.Id, petId);
            historyWindow.Owner = this;
            historyWindow.ShowDialog();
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
