using System;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TwinCAT.Ads;

namespace SmartDogData
{
    public class SimDevice
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("serial_number")]
        public string SerialNumber { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;
    }

    public class DogStateData
    {
        [JsonPropertyName("pressure")]
        public int Pressure { get; set; } = 500;

        [JsonPropertyName("vibration")]
        public int Vibration { get; set; } = 200;

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; } = 22.0;

        [JsonPropertyName("humidity")]
        public double Humidity { get; set; } = 50.0;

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

        // 센서 착용 상태 (DI0 전원과 독립적)
        [JsonPropertyName("fiber_active")]
        public bool FiberActive { get; set; }

        [JsonPropertyName("proximity_active")]
        public bool ProximityActive { get; set; }
    }

    public partial class MainWindow : Window
    {
        private readonly Brush _active1Brush = (Brush)new BrushConverter().ConvertFrom("#2ECC71");   // DI 활성 (Green)
        private readonly Brush _inactiveBrush = (Brush)new BrushConverter().ConvertFrom("#ECEFF1"); // 비활성 (Gray)
        private readonly Brush _active2Brush = (Brush)new BrushConverter().ConvertFrom("#FFEA553D"); // DO 활성 (Red)

        private const string SupabaseUrl = "https://jxdmostrmrxnvzkdmruk.supabase.co";
        private const string SupabaseKey = "sb_publishable_Kwnsw-1SaHRcBEJC4qxfJw_D8dkQQRu";

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct ST_DigitalInput_RAW { public ushort Bits; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct ST_DigitalOutput_RAW { public ushort Bits; }

        private AdsClient _adsClient;
        private DispatcherTimer _plcTimer;
        private DispatcherTimer _historyTimer;
        private bool _isPlcConnected = false;

        private ClientWebSocket? _webSocket;
        private CancellationTokenSource? _wsCts;
        private static readonly HttpClient _httpClient = new HttpClient();
        private bool _isWsConnected = false;
        private int _wsRef = 1;

        private DogStateData _state = new DogStateData();

        private bool _prevLamp0 = false;
        private bool _wasPressed = false;
        private bool _detachedAfterPress = false; // 압박 감지 후 목줄 탈착 이력 추적용
        private string _prevLoggedStatus = "미착용";
        private bool _fiberActive = true;
        private bool _proximityActive = true;
        private bool _di0Active = false;
        private bool _prevDi0Raw = false;   // 물리 DI0 직전 틱 상태 (Rising Edge 감지용)
        private bool _di1Active = false;
        private bool _di2Active = false;
        private bool _di3Active = false;
        private DateTime? _powerOnTime = null;
        private bool? _prevLamp0DbState = null;    // DB에 마지막으로 저장된 전원 상태
        private bool _prevWearingDbState = false;   // DB에 마지막으로 저장된 착용 상태

        private bool _isSimulatingHot = false;
        private bool _isSimulatingCold = false;
        private bool _isSimulatingHungry = false;
        private bool _isSimulatingPressure = false;

        private double _tempHotThreshold = 30.0;
        private double _tempColdThreshold = 18.0;
        private int _vibeMaxThreshold = 4000;
        private int _pressMaxThreshold = 2000;

        private long _selectedDeviceId = 1;
        private long? _activePetId = null;

        public MainWindow()
        {
            InitializeComponent();

            _adsClient = new AdsClient();
            
            _plcTimer = new DispatcherTimer();
            _plcTimer.Interval = TimeSpan.FromMilliseconds(500); 
            _plcTimer.Tick += PlcTimer_Tick;

            _historyTimer = new DispatcherTimer();
            _historyTimer.Interval = TimeSpan.FromSeconds(10); // 10초에 한 번 저장
            _historyTimer.Tick += HistoryTimer_Tick;

            _ = LoadDevicesAsync();

            // 기본적으로 시뮬레이터 모드로 타이머를 시작하여 실시간 값을 표시하고 송신합니다.
            SetTextBoxesReadOnly(false);
            _plcTimer.Start();
            _historyTimer.Start();
        }

        private async Task LoadDevicesAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/devices?select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        var devices = JsonSerializer.Deserialize<System.Collections.Generic.List<SimDevice>>(json);
                        Dispatcher.Invoke(() =>
                        {
                            cbDeviceSelection.ItemsSource = devices;
                            if (devices != null && devices.Count > 0)
                            {
                                cbDeviceSelection.SelectedIndex = 0;
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"LoadDevicesAsync Error: {ex.Message}");
            }
        }

         private void cbDeviceSelection_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (cbDeviceSelection.SelectedItem is SimDevice selectedDev)
            {
                _selectedDeviceId = selectedDev.Id;
                _ = LoadActivePetForDeviceAsync(_selectedDeviceId);

                if (_isWsConnected)
                {
                    _ = ReconnectWsForDeviceAsync(_selectedDeviceId);
                }
                else
                {
                    ConnectSupabaseWebSocket(_selectedDeviceId);
                }
            }
        }

        private async Task LoadActivePetForDeviceAsync(long deviceId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/pet_devices?device_id=eq.{deviceId}&is_active=eq.true&select=pet_id";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        using (var doc = JsonDocument.Parse(json))
                        {
                            var root = doc.RootElement;
                            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                            {
                                var first = root[0];
                                if (first.TryGetProperty("pet_id", out var petIdProp) && petIdProp.ValueKind != JsonValueKind.Null)
                                {
                                    _activePetId = petIdProp.GetInt64();
                                    Console.WriteLine($"[기기 연동 펫 조회 성공] Device={deviceId}, Pet={_activePetId}");
                                    return;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"LoadActivePetForDeviceAsync Error: {ex.Message}");
            }
            _activePetId = null;
            Console.WriteLine($"[기기 연동 펫 없음] Device={deviceId}");
        }

        private async Task ReconnectWsForDeviceAsync(long deviceId)
        {
            if (_webSocket != null)
            {
                if (_webSocket.State == WebSocketState.Open)
                {
                    try
                    {
                        await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Switching Device", CancellationToken.None);
                    }
                    catch { }
                }
                _wsCts?.Cancel();
                _webSocket.Dispose();
                _webSocket = null;
            }
            _isWsConnected = false;
            Dispatcher.Invoke(() =>
            {
                txtSupabaseStatus.Text = "Supabase: Reconnecting...";
                txtSupabaseStatus.Foreground = _inactiveBrush;
            });

            ConnectSupabaseWebSocket(deviceId);
        }

        private void SetTextBoxesReadOnly(bool readOnly)
        {
            txtPressure.IsReadOnly = readOnly;
            txtVibration.IsReadOnly = readOnly;
            txtTemperature.IsReadOnly = readOnly;
            txtHumidity.IsReadOnly = readOnly;
        }

        private async void PlcTimer_Tick(object? sender, EventArgs e)
        {
            await ProcessPlcDataAsync();
        }

        private async Task ProcessPlcDataAsync()
        {
            bool di0 = false, di1 = false, di2 = false, di3 = false;
            int rawPressure = _state.Pressure;
            int rawVibration = _state.Vibration;
            double temperature = _state.Temperature;
            double humidity = _state.Humidity;

            if (_isPlcConnected && _adsClient.IsConnected)
            {
                try
                {
                    uint hDI = _adsClient.CreateVariableHandle("GVL.NX_ID5342");
                    uint hAI = _adsClient.CreateVariableHandle("GVL.NX_AD4203");

                    var rawInput = (ST_DigitalInput_RAW)_adsClient.ReadAny(hDI, typeof(ST_DigitalInput_RAW));
                    byte[] analogBytes = (byte[])_adsClient.ReadAny(hAI, typeof(byte[]), new int[] { 16 });

                    short pressureRaw = BitConverter.ToInt16(analogBytes, 0);
                    short vibrationRaw = BitConverter.ToInt16(analogBytes, 2);
                    short tempRaw = BitConverter.ToInt16(analogBytes, 4);
                    short humidRaw = BitConverter.ToInt16(analogBytes, 6);

                    temperature = (tempRaw + 2970) * 0.0061 - 21.5;
                    humidity = (humidRaw + 2700) * 0.0073;
                    rawPressure = pressureRaw;
                    rawVibration = vibrationRaw;

                    _fiberActive = (rawInput.Bits & (1 << 4)) != 0;
                    _proximityActive = (rawInput.Bits & (1 << 5)) != 0;

                    // 물리 DI0 버튼 Rising Edge (0→1) 감지 → 내부 전원 상태 토글
                    bool di0Raw = (rawInput.Bits & (1 << 0)) != 0;
                    if (di0Raw && !_prevDi0Raw)
                    {
                        _di0Active = !_di0Active;
                    }
                    _prevDi0Raw = di0Raw;

                    di0 = _di0Active;  // 토글로 유지되는 전원 상태
                    di1 = (rawInput.Bits & (1 << 1)) != 0; 
                    di2 = (rawInput.Bits & (1 << 2)) != 0; 
                    di3 = (rawInput.Bits & (1 << 3)) != 0; 

                    _adsClient.DeleteVariableHandle(hDI);
                    _adsClient.DeleteVariableHandle(hAI);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"PLC Read Error: {ex.Message}");
                }
            }
            else
            {
                if (txtTemperature.IsFocused && double.TryParse(txtTemperature.Text, out double tempVal))
                {
                    _state.Temperature = tempVal;
                    temperature = tempVal;
                }
                else
                {
                    temperature = _state.Temperature;
                }

                if (txtHumidity.IsFocused && double.TryParse(txtHumidity.Text, out double humidVal))
                {
                    _state.Humidity = humidVal;
                    humidity = humidVal;
                }
                else
                {
                    var rand = new Random();
                    humidity = Math.Clamp(_state.Humidity + rand.NextDouble() - 0.5, 30.0, 90.0);
                    _state.Humidity = humidity;
                }

                if (txtPressure.IsFocused && int.TryParse(txtPressure.Text, out int pressVal))
                {
                    _state.Pressure = pressVal;
                    rawPressure = pressVal;
                }
                else
                {
                    rawPressure = _state.Pressure;
                }

                if (txtVibration.IsFocused && int.TryParse(txtVibration.Text, out int vibeVal))
                {
                    _state.Vibration = vibeVal;
                    rawVibration = vibeVal;
                }
                else
                {
                    rawVibration = _state.Vibration;
                }

                di0 = _di0Active;
                di1 = _di1Active;
                di2 = _di2Active;
                di3 = _di3Active;
            }

            if (_state.AcActive) di1 = true;
            if (_state.HeaterActive) di2 = true;
            if (_state.FeederActive) di3 = true;

            // 1분 미착용 시 자동 전원 OFF 로직
            if (di0)
            {
                bool tempAttached = _fiberActive && _proximityActive;
                if (!tempAttached)
                {
                    if (_powerOnTime == null)
                    {
                        _powerOnTime = DateTime.UtcNow;
                    }
                    else if ((DateTime.UtcNow - _powerOnTime.Value).TotalSeconds >= 60)
                    {
                        di0 = false;
                        _di0Active = false;
                        _powerOnTime = null;
                    }
                }
                else
                {
                    _powerOnTime = null;
                }
            }
            else
            {
                _powerOnTime = null;
            }

            _state.Lamp0 = di0;

            // 전원 상태가 변경되었을 때만 DB에 저장
            if (_state.Lamp0 != _prevLamp0DbState)
            {
                _prevLamp0DbState = _state.Lamp0;
                _ = SaveCollarPowerToDbAsync(_state.Lamp0);
            }

            bool isAttached = _fiberActive && _proximityActive; // Fiber와 Proximity 둘 다 켜져야 착용 상태

            // 센서 착용 상태를 _state에 항상 반영 (전원과 독립적)
            _state.FiberActive = _fiberActive;
            _state.ProximityActive = _proximityActive;

            // 착용 상태가 변경되었을 때만 DB에 저장
            if (isAttached != _prevWearingDbState)
            {
                _prevWearingDbState = isAttached;
                _ = SaveWearingStatusToDbAsync(isAttached);
            }

            if (!_state.Lamp0)
            {
                // 전원 OFF
                _state.DogStatus = "미착용";
                _state.Lamp1 = false;
                _state.Lamp2 = false;
                _state.Lamp3 = false;
                _state.AcActive = false;
                _state.HeaterActive = false;
                _state.FeederActive = false;

                if (!_isPlcConnected)
                {
                    _state.Temperature = 22.0;
                    _state.Pressure = 500;
                    _state.Vibration = 200;
                }
            }
            else
            {
                // 전원 ON
                if (!isAttached)
                {
                    // 센서 미착용 시
                    _state.DogStatus = "미착용";
                    _state.Lamp1 = false;
                    _state.Lamp2 = false;
                    _state.Lamp3 = false;
                    _state.AcActive = false;
                    _state.HeaterActive = false;
                    _state.FeederActive = false;

                    if (_wasPressed)
                    {
                        _detachedAfterPress = true; // 압박 감지 후 탈착 발생 기록
                    }

                    if (!_isPlcConnected)
                    {
                        _state.Temperature = 22.0;
                        _state.Pressure = 500;
                        _state.Vibration = 200;
                    }
                }
                else
                {
                    // 정상 착용 중일 때
                    if (_prevLoggedStatus == "미착용" || _state.DogStatus == "미착용")
                    {
                        _state.DogStatus = "정상";
                    }

                    // 1. 탈착 후 재착용 시 압력이 정상 수치이면 압박 이벤트 해소
                    if (_wasPressed && _detachedAfterPress && rawPressure < _pressMaxThreshold)
                    {
                        _state.Pressure = rawPressure;
                        _state.Lamp3 = false;
                        _wasPressed = false;
                        _detachedAfterPress = false;
                        _state.DogStatus = "정상";
                        await InsertEventLogAsync("이벤트해소", "압박", "정상", rawPressure, _state.Vibration, _state.Temperature);
                    }
                    // 2. 전원 토글(OFF -> ON) 시 압박 이벤트 해소
                    else if (!_prevLamp0 && _state.Lamp0 && _wasPressed)
                    {
                        _state.Pressure = 500;
                        rawPressure = 500;
                        _state.Lamp3 = false;
                        _wasPressed = false;
                        _detachedAfterPress = false;
                        await InsertEventLogAsync("이벤트해소", "압박", "정상", rawPressure, _state.Vibration, _state.Temperature);
                    }

                    if (_isSimulatingPressure)
                    {
                        rawPressure = _pressMaxThreshold + 200;
                    }
                    else if (_state.Lamp3 && _wasPressed)
                    {
                        if (!_isPlcConnected && _state.Pressure >= _pressMaxThreshold)
                        {
                            rawPressure = 500;
                        }
                        if (rawPressure < _pressMaxThreshold)
                        {
                            _state.Lamp3 = false;
                            _wasPressed = false;
                            _detachedAfterPress = false;
                            _state.DogStatus = "정상";
                        }
                    }

                    _state.Pressure = rawPressure;
                    _state.Vibration = rawVibration;
                    _state.Temperature = temperature;
                    _state.Humidity = humidity;

                    bool isTempOutOfRange = _state.Temperature < _tempColdThreshold || _state.Temperature > _tempHotThreshold;
                    bool isVibrating = _state.Vibration >= _vibeMaxThreshold;

                    if ((isTempOutOfRange && isVibrating) || _isSimulatingHot || _isSimulatingCold)
                    {
                        _state.Lamp1 = true;
                        if (_isSimulatingHot) _state.DogStatus = "더움";
                        else if (_isSimulatingCold) _state.DogStatus = "추움";
                        else _state.DogStatus = _state.Temperature > _tempHotThreshold ? "더움" : "추움";
                    }

                    if (_state.Lamp1)
                    {
                        if (di1)
                        {
                            _state.AcActive = true;
                            _state.HeaterActive = false;
                            _state.Temperature = Math.Max(_state.Temperature - 0.5, 23.0);
                        }
                        else if (di2)
                        {
                            _state.HeaterActive = true;
                            _state.AcActive = false;
                            _state.Temperature = Math.Min(_state.Temperature + 0.5, 23.0);
                        }

                        if (_state.Temperature > _tempColdThreshold && _state.Temperature < _tempHotThreshold)
                        {
                            if (!_isSimulatingHot && !_isSimulatingCold)
                            {
                                _state.Lamp1 = false;
                                _state.AcActive = false;
                                _state.HeaterActive = false;
                                string resolvedFrom = _state.DogStatus;
                                _state.DogStatus = "정상";
                                await InsertEventLogAsync("이벤트해소", resolvedFrom, "정상", _state.Pressure, _state.Vibration, _state.Temperature);
                            }
                        }
                    }

                    if ((!_state.Lamp1 && isVibrating) || _isSimulatingHungry)
                    {
                        _state.Lamp2 = true;
                        _state.DogStatus = "배고픔";
                    }

                    if (_state.Lamp2)
                    {
                        if (di3)
                        {
                            _state.FeederActive = true;
                            _state.Vibration = Math.Max(_state.Vibration - 200, 200);
                        }

                        if (_state.Vibration < _vibeMaxThreshold)
                        {
                            if (!_isSimulatingHungry)
                            {
                                _state.Lamp2 = false;
                                _state.FeederActive = false;
                                _state.DogStatus = "정상";
                                await InsertEventLogAsync("이벤트해소", "배고픔", "정상", _state.Pressure, _state.Vibration, _state.Temperature);
                            }
                        }
                    }

                    if (_state.Pressure >= _pressMaxThreshold)
                    {
                        _state.Lamp3 = true;
                        _state.DogStatus = "압박";
                        _wasPressed = true;
                    }
                }
            }

            if (_state.DogStatus != _prevLoggedStatus)
            {
                string eventName = _state.DogStatus switch
                {
                    "미착용" => "착용해제",
                    "정상" => _prevLoggedStatus == "미착용" ? "목줄착용" : "이벤트해소",
                    "더움" => "열사병위험감지",
                    "추움" => "한랭경고감지",
                    "배고픔" => "배고픔감지",
                    "압박" => "압박경고감지",
                    _ => "상태변경"
                };

                await InsertEventLogAsync(eventName, _prevLoggedStatus, _state.DogStatus, _state.Pressure, _state.Vibration, _state.Temperature);
                _prevLoggedStatus = _state.DogStatus;
            }

            _prevLamp0 = _state.Lamp0;

            if (_state.Lamp0 && isAttached)
            {
                await ApplySimulationTriggersToLampsAsync();
            }

            UpdateUi(di0, di1, di2, di3);

            await BroadcastSensorDataAsync();

            if (_isPlcConnected && _adsClient.IsConnected)
            {
                try
                {
                    uint hDigitalOutput = _adsClient.CreateVariableHandle("GVL.NX_OD5121");
                    ST_DigitalOutput_RAW output = new ST_DigitalOutput_RAW { Bits = 0 };

                    if (_state.Lamp0) output.Bits |= (1 << 0);
                    if (_state.Lamp1) output.Bits |= (1 << 1);
                    if (_state.Lamp2) output.Bits |= (1 << 2);
                    if (_state.Lamp3) output.Bits |= (1 << 3);

                    _adsClient.WriteAny(hDigitalOutput, output);
                    _adsClient.DeleteVariableHandle(hDigitalOutput);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"PLC Write Error: {ex.Message}");
                }
            }
        }

        private void UpdateUi(bool di0, bool di1, bool di2, bool di3)
        {
            txtFiberSensor.Text = _fiberActive ? "착용" : "미착용";
            txtFiberSensor.Foreground = _fiberActive ? _active1Brush : _active2Brush;
            txtProximitySensor.Text = _proximityActive ? "착용" : "미착용";
            txtProximitySensor.Foreground = _proximityActive ? _active1Brush : _active2Brush;

            if (!txtPressure.IsFocused) txtPressure.Text = _state.Pressure.ToString();
            if (!txtVibration.IsFocused) txtVibration.Text = _state.Vibration.ToString();
            if (!txtTemperature.IsFocused) txtTemperature.Text = $"{_state.Temperature:F1}";
            if (!txtHumidity.IsFocused) txtHumidity.Text = $"{_state.Humidity:F1}";

            txtCollarPower.Text = di0 ? "전원 ON" : "전원 OFF";
            txtCollarPower.Foreground = di0 ? _active1Brush : _active2Brush;

            elDI1.Fill = di0 ? _active1Brush : _inactiveBrush;
            elDI2.Fill = di1 ? _active1Brush : _inactiveBrush;
            elDI3.Fill = di2 ? _active1Brush : _inactiveBrush;
            elDI4.Fill = di3 ? _active1Brush : _inactiveBrush;

            elDO1.Fill = _state.Lamp0 ? _active2Brush : _inactiveBrush;
            elDO2.Fill = _state.Lamp1 ? _active2Brush : _inactiveBrush;
            elDO3.Fill = _state.Lamp2 ? _active2Brush : _inactiveBrush;
            elDO4.Fill = _state.Lamp3 ? _active2Brush : _inactiveBrush;
        }

        private async void elDI1_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di0Active = !_di0Active;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void elDI2_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di1Active = true;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void elDI2_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di1Active = false;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void elDI3_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di2Active = true;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void elDI3_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di2Active = false;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void elDI4_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di3Active = true;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void elDI4_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                _di3Active = false;
                e.Handled = true;
                await ProcessPlcDataAsync();
            }
        }

        private async void ConnectSupabaseWebSocket(long deviceId)
        {
            string wsUrl = SupabaseUrl.Replace("https://", "wss://") + "/realtime/v1/websocket?apikey=" + SupabaseKey;
            var ws = new ClientWebSocket();
            var cts = new CancellationTokenSource();
            _webSocket = ws;
            _wsCts = cts;

            try
            {
                await ws.ConnectAsync(new Uri(wsUrl), cts.Token);
                _isWsConnected = true;
                txtSupabaseStatus.Text = "Supabase: Connected";
                txtSupabaseStatus.Foreground = _active1Brush;

                await SendWsMessageAsync(ws, cts.Token, "phoenix", "phx_join", new { });
                await SendWsMessageAsync(ws, cts.Token, $"realtime:device-{deviceId}", "phx_join", new { config = new { broadcast = new { self = true } } });

                _ = ReceiveWsLoopAsync(deviceId, ws, cts);
                _ = HeartbeatLoopAsync(ws, cts);
            }
            catch (Exception ex)
            {
                _isWsConnected = false;
                txtSupabaseStatus.Text = "Supabase: WebSock Fail";
                txtSupabaseStatus.Foreground = _active2Brush;
                Console.WriteLine($"WebSocket Connection Error: {ex.Message}");
            }
        }

        private async Task ReceiveWsLoopAsync(long deviceId, ClientWebSocket ws, CancellationTokenSource cts)
        {
            var buffer = new byte[8192];
            try
            {
                while (!cts.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        Dispatcher.Invoke(() => txtSupabaseStatus.Text = "Supabase: WS Closed");
                        break;
                    }

                    string json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    Console.WriteLine($"Received: {json}");

                    ParseRealtimeMessage(json);
                }
            }
            catch
            {
                if (cts.IsCancellationRequested)
                {
                    return; // 재접속 없이 스레드 정상 종료
                }

                if (_selectedDeviceId == deviceId)
                {
                    _isWsConnected = false;
                    Dispatcher.Invoke(() =>
                    {
                        txtSupabaseStatus.Text = "Supabase: WS Disconnected";
                        txtSupabaseStatus.Foreground = _inactiveBrush;
                    });
                    await Task.Delay(5000);

                    if (_selectedDeviceId == deviceId && !cts.IsCancellationRequested)
                    {
                        ConnectSupabaseWebSocket(deviceId);
                    }
                }
            }
        }

        private async Task HeartbeatLoopAsync(ClientWebSocket ws, CancellationTokenSource cts)
        {
            try
            {
                while (!cts.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    await Task.Delay(15000, cts.Token);
                    await SendWsMessageAsync(ws, cts.Token, "phoenix", "heartbeat", new { });
                }
            }
            catch { }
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

                        if (subEvent == "control_command")
                        {
                            var innerData = payload.GetProperty("payload");
                            if (innerData.TryGetProperty("ac_active", out var acProp))
                            {
                                _state.AcActive = acProp.GetBoolean();
                            }
                            if (innerData.TryGetProperty("heater_active", out var heaterProp))
                            {
                                _state.HeaterActive = heaterProp.GetBoolean();
                            }
                            if (innerData.TryGetProperty("feeder_active", out var feederProp))
                            {
                                _state.FeederActive = feederProp.GetBoolean();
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

        private async void HistoryTimer_Tick(object? sender, EventArgs e)
        {
            await InsertSensorHistoryAsync(_state.Temperature, _state.Humidity, _state.Vibration, _state.Pressure);
        }

        private async Task InsertSensorHistoryAsync(double temp, double humid, int vibe, int press)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/sensor_history";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    request.Headers.Add("Prefer", "return=representation");

                    var payload = new
                    {
                        device_id = _selectedDeviceId,
                        temperature = temp,
                        humidity = humid,
                        vibration = vibe,
                        pressure = press,
                        created_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
                    };

                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        string err = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"[히스토리 기록 실패] {response.StatusCode} - {err}");
                    }
                    else
                    {
                        Console.WriteLine($"[히스토리 기록 성공] Temp={temp}, Humid={humid}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[히스토리 기록 예외] {ex.Message}");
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
            System.IO.File.AppendAllText("ws_send_log.txt", $"{DateTime.Now}: Sent {eventName}\n");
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
            System.IO.File.AppendAllText("ws_send_log.txt", $"{DateTime.Now}: Sent {eventName}\n");
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _wsCts!.Token);
        }

        private async Task BroadcastSensorDataAsync()
        {
            if (!_isWsConnected || _webSocket == null || _webSocket.State != WebSocketState.Open) return;

            try
            {
                var payload = new
                {
                    type = "broadcast",
                    @event = "sensor_data",
                    payload = _state
                };
                await SendWsMessageAsync($"realtime:device-{_selectedDeviceId}", "broadcast", payload);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Broadcast Error: {ex.Message}");
            }
        }

        /// <summary>collar_state 테이블 (id=선택된장비ID 행)에 전원 상태를 PATCH합니다.</summary>
        private async Task SaveCollarPowerToDbAsync(bool powerOn)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/collar_state?id=eq.{_selectedDeviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var payload = new
                    {
                        collar_power = powerOn,
                        updated_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
                    };

                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        string err = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"[전원상태 DB 저장 실패] {response.StatusCode} - {err}");
                    }
                    else
                    {
                        Console.WriteLine($"[전원상태 DB 저장 성공] collar_power = {powerOn}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SaveCollarPowerToDbAsync Error: {ex.Message}");
            }
        }

        private async Task SaveWearingStatusToDbAsync(bool isWearing)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/collar_state?id=eq.{_selectedDeviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var payload = new
                    {
                        wearing_status = isWearing,
                        updated_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
                    };

                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        string err = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"[착용상태 DB 저장 실패] {response.StatusCode} - {err}");
                    }
                    else
                    {
                        Console.WriteLine($"[착용상태 DB 저장 성공] wearing_status = {isWearing}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SaveWearingStatusToDbAsync Error: {ex.Message}");
            }
        }

        private async Task InsertEventLogAsync(string eventName, string fromState, string toState, int press, int vibe, double temp)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/event_logs";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    request.Headers.Add("Prefer", "return=representation");

                    var payload = new
                    {
                        device_id = _selectedDeviceId,
                        pet_id = _activePetId,
                        event_name = eventName,
                        status_from = fromState,
                        status_to = toState,
                        captured_sensors = new { pressure = press, vibration = vibe, temperature = temp },
                        created_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
                    };

                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        string err = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"[DB 기록 실패] {response.StatusCode} - {err}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Database Insert Exception: {ex.Message}");
            }
        }

        private void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_isPlcConnected)
                {
                    _adsClient.Connect(851);
                    if (_adsClient.IsConnected)
                    {
                        _isPlcConnected = true;
                        _plcTimer.Start();
                        txtStatus.Text = "SYSTEM STATUS: ONLINE";
                        txtStatus.Foreground = _active1Brush;
                        MessageBox.Show("TwinCAT PLC 장비에 연결되었습니다.", "연결 성공", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    _plcTimer.Stop();
                    _adsClient.Disconnect();
                    _isPlcConnected = false;
                    txtStatus.Text = "SYSTEM STATUS: OFFLINE";
                    txtStatus.Foreground = _active2Brush;
                    MessageBox.Show("TwinCAT PLC 장비 연결을 종료했습니다.", "연결 종료", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                _isPlcConnected = false;
                _plcTimer.Stop();
                txtStatus.Text = "SYSTEM STATUS: OFFLINE";
                txtStatus.Foreground = _active2Brush;
                MessageBox.Show($"TwinCAT 연결 오류 (시뮬레이터 모드로 계속 가능): {ex.Message}", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                
                _plcTimer.Start();
            }
        }

        private async void btnExport_Click(object sender, RoutedEventArgs e)
        {
            btnExport.IsEnabled = false;
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/pets?select=*&order=id.asc";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        using (var doc = JsonDocument.Parse(json))
                        {
                            var root = doc.RootElement;
                            if (root.ValueKind == JsonValueKind.Array)
                            {
                                var sb = new StringBuilder();
                                sb.AppendLine("ID,OwnerID,Name,Species,CreatedAt");
                                foreach (var pet in root.EnumerateArray())
                                {
                                    long id = pet.GetProperty("id").GetInt64();
                                    string ownerId = pet.GetProperty("owner_id").GetString() ?? "";
                                    string name = pet.GetProperty("name").GetString() ?? "";
                                    string species = pet.GetProperty("species").GetString() ?? "";
                                    string createdAt = pet.GetProperty("created_at").GetString() ?? "";

                                    name = name.Replace(",", " ");
                                    species = species.Replace(",", " ");

                                    sb.AppendLine($"{id},{ownerId},{name},{species},{createdAt}");
                                }

                                var saveFileDialog = new Microsoft.Win32.SaveFileDialog
                                {
                                    Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                                    FileName = $"smartpet_dogs_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                                };

                                if (saveFileDialog.ShowDialog() == true)
                                {
                                    File.WriteAllText(saveFileDialog.FileName, sb.ToString(), Encoding.UTF8);
                                    MessageBox.Show("전체 반려견 데이터를 CSV 파일로 내보냈습니다.", "내보내기 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                                }
                            }
                        }
                    }
                    else
                    {
                        MessageBox.Show($"데이터 조회 실패: {response.StatusCode}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"내보내기 중 오류가 발생했습니다: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExport.IsEnabled = true;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _plcTimer?.Stop();
            if (_adsClient != null && _adsClient.IsConnected)
            {
                _adsClient.Disconnect();
            }
            
            _wsCts?.Cancel();
            _webSocket?.Dispose();
            base.OnClosed(e);
        }

        private async Task UpdateSimulationTriggerAsync(string fieldName, bool value)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.{_selectedDeviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var payload = new Dictionary<string, bool> { { fieldName, value } };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"Error patching trigger: {response.StatusCode}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error patching simulation trigger: {ex.Message}");
            }
        }

        private async void btnSimHot_Click(object sender, RoutedEventArgs e)
        {
            await UpdateSimulationTriggerAsync("force_hot_event", true);
        }

        private async void btnSimCold_Click(object sender, RoutedEventArgs e)
        {
            await UpdateSimulationTriggerAsync("force_cold_event", true);
        }

        private async void btnSimHungry_Click(object sender, RoutedEventArgs e)
        {
            await UpdateSimulationTriggerAsync("force_hungry_event", true);
        }


        private async Task ApplySimulationTriggersToLampsAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.{_selectedDeviceId}&select=force_hot_event,force_cold_event,force_hungry_event,force_pressure_event";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        using (var doc = JsonDocument.Parse(json))
                        {
                            var root = doc.RootElement;
                            if (root.GetArrayLength() > 0)
                            {
                                var item = root[0];
                                
                                bool hot = false;
                                if (item.TryGetProperty("force_hot_event", out var hotProp))
                                    hot = hotProp.GetBoolean();
                                    
                                bool cold = false;
                                if (item.TryGetProperty("force_cold_event", out var coldProp))
                                    cold = coldProp.GetBoolean();
                                    
                                bool hungry = false;
                                if (item.TryGetProperty("force_hungry_event", out var hungryProp))
                                    hungry = hungryProp.GetBoolean();
                                    
                                bool pressure = false;
                                if (item.TryGetProperty("force_pressure_event", out var pressureProp))
                                    pressure = pressureProp.GetBoolean();

                                _isSimulatingHot = hot;
                                _isSimulatingCold = cold;
                                _isSimulatingHungry = hungry;
                                _isSimulatingPressure = pressure;

                                if (hot || cold) _state.Lamp1 = true;
                                if (hungry) _state.Lamp2 = true;
                                if (pressure) _state.Lamp3 = true;
                            }
                        }
                    }
                }

                // 어드민 설정도 함께 가져오기
                string settingsUrl = $"{SupabaseUrl}/rest/v1/admin_settings?id=eq.{_selectedDeviceId}&select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, settingsUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        using (var doc = JsonDocument.Parse(json))
                        {
                            var root = doc.RootElement;
                            if (root.GetArrayLength() > 0)
                            {
                                var item = root[0];
                                _tempHotThreshold = item.GetProperty("temp_hot").GetDouble();
                                _tempColdThreshold = item.GetProperty("temp_cold").GetDouble();
                                _vibeMaxThreshold = (int)item.GetProperty("vibe_max").GetDouble();
                                _pressMaxThreshold = (int)item.GetProperty("press_max").GetDouble();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching simulation triggers: {ex.Message}");
            }
        }

        private async void txtFiberSensor_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            _fiberActive = !_fiberActive;
            await ProcessPlcDataAsync();
        }

        private async void txtProximitySensor_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isPlcConnected) return;
            _proximityActive = !_proximityActive;
            await ProcessPlcDataAsync();
        }

        private async void btnRefreshDevices_Click(object sender, RoutedEventArgs e)
        {
            await LoadDevicesAsync();
        }

        private async void btnInsertHistoryNow_Click(object sender, RoutedEventArgs e)
        {
            btnInsertHistoryNow.IsEnabled = false;
            try
            {
                await InsertSensorHistoryAsync(_state.Temperature, _state.Humidity, _state.Vibration, _state.Pressure);
                MessageBox.Show("현재 센서 데이터 스냅샷이 Supabase sensor_history 테이블에 성공적으로 추가되었습니다.", "기록 완료", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"데이터 기록 중 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnInsertHistoryNow.IsEnabled = true;
            }
        }
    }
}
