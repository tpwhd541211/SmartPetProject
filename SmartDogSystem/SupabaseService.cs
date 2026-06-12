using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace SmartDogSystem
{
    public class SensorHistory
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("device_id")]
        public int DeviceId { get; set; }

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("humidity")]
        public double Humidity { get; set; }

        [JsonPropertyName("vibration")]
        public double Vibration { get; set; }

        [JsonPropertyName("pressure")]
        public double Pressure { get; set; }

        [JsonPropertyName("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    public class SimulationTriggers
    {
        [JsonPropertyName("force_hot_event")]
        public bool ForceHotEvent { get; set; }

        [JsonPropertyName("force_cold_event")]
        public bool ForceColdEvent { get; set; }

        [JsonPropertyName("force_hungry_event")]
        public bool ForceHungryEvent { get; set; }

        [JsonPropertyName("force_pressure_event")]
        public bool ForcePressureEvent { get; set; }
    }
    public class AdminSettings
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("temp_hot")]
        public double TempHot { get; set; }

        [JsonPropertyName("temp_cold")]
        public double TempCold { get; set; }

        [JsonPropertyName("vibe_max")]
        public double VibeMax { get; set; }

        [JsonPropertyName("press_max")]
        public double PressMax { get; set; }
    }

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

        // 센서 착용 상태 (DI0 전원과 독립적)
        [JsonPropertyName("fiber_active")]
        public bool FiberActive { get; set; }

        [JsonPropertyName("proximity_active")]
        public bool ProximityActive { get; set; }
    }

    public class UserProfile
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("login_id")]
        public string LoginId { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("phone")]
        public string Phone { get; set; } = string.Empty;

        [JsonPropertyName("dog_name")]
        public string DogName { get; set; } = string.Empty;

        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty; // "일반사용자", "어드민대기", "관리자"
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

    public static class SupabaseService
    {
        public const string SupabaseUrl = "https://jxdmostrmrxnvzkdmruk.supabase.co";
        public const string SupabaseKey = "sb_publishable_Kwnsw-1SaHRcBEJC4qxfJw_D8dkQQRu";
        private static readonly HttpClient _httpClient = new HttpClient();

        // --- Supabase Auth: 회원가입 ---
        public static async Task<(string? uuid, string? errorMessage)> SignUpAsync(string loginId, string password)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/auth/v1/signup";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);

                    var payload = new { email = $"{loginId}@smartdog.com", password = password };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    string responseJson = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        using (var doc = JsonDocument.Parse(responseJson))
                        {
                            var root = doc.RootElement;
                            if (root.TryGetProperty("id", out var idProp))
                            {
                                return (idProp.GetString(), null);
                            }
                            else if (root.TryGetProperty("user", out var userProp) && userProp.TryGetProperty("id", out var userIdProp))
                            {
                                return (userIdProp.GetString(), null);
                            }
                        }
                        return (null, $"가입 성공했으나 ID 파싱에 실패했습니다. 응답 본문: {responseJson}");
                    }
                    else
                    {
                        string errMsg = responseJson;
                        try
                        {
                            using (var doc = JsonDocument.Parse(responseJson))
                            {
                                if (doc.RootElement.TryGetProperty("msg", out var msgProp))
                                {
                                    errMsg = msgProp.GetString() ?? responseJson;
                                }
                            }
                        }
                        catch {}
                        Console.WriteLine($"SignUp API Fail: {response.StatusCode} - {responseJson}");
                        return (null, errMsg);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SignUpAsync Error: {ex.Message}");
                return (null, ex.Message);
            }
        }

        // --- Supabase Auth: 로그인 ---
        public static async Task<string?> SignInAsync(string loginId, string password)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/auth/v1/token?grant_type=password";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);

                    var payload = new { email = $"{loginId}@smartdog.com", password = password };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    string responseJson = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        using (var doc = JsonDocument.Parse(responseJson))
                        {
                            var user = doc.RootElement.GetProperty("user");
                            return user.GetProperty("id").GetString();
                        }
                    }
                    else
                    {
                        Console.WriteLine($"SignIn API Fail: {response.StatusCode} - {responseJson}");
                        System.Diagnostics.Debug.WriteLine($"SignIn API Fail: {response.StatusCode} - {responseJson}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SignInAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- Profiles: 내 프로필 가져오기 ---
        public static async Task<UserProfile?> GetProfileAsync(string userId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/profiles?id=eq.{userId}&select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        var list = JsonSerializer.Deserialize<List<UserProfile>>(json);
                        if (list != null && list.Count > 0)
                        {
                            return list[0];
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetProfileAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- Profiles: 프로필 데이터 생성 ---
        public static async Task<(bool success, string? errorMessage)> CreateProfileAsync(UserProfile profile)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/profiles";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    string json = JsonSerializer.Serialize(profile);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    string responseJson = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        string errMsg = responseJson;
                        try
                        {
                            using (var doc = JsonDocument.Parse(responseJson))
                            {
                                if (doc.RootElement.TryGetProperty("message", out var msgProp))
                                {
                                    errMsg = msgProp.GetString() ?? responseJson;
                                }
                            }
                        }
                        catch {}
                        Console.WriteLine($"CreateProfile API Fail: {response.StatusCode} - {responseJson}");
                        return (false, errMsg);
                    }
                    return (true, null);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"CreateProfileAsync Error: {ex.Message}");
                return (false, ex.Message);
            }
        }

        // --- Profiles: 어드민 승인 대기 유저 가져오기 ---
        public static async Task<List<UserProfile>?> GetPendingAdminsAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/profiles?role=eq.어드민대기&select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        return JsonSerializer.Deserialize<List<UserProfile>>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetPendingAdminsAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- Profiles: 역할 변경 (승인 / 반려) ---
        public static async Task<bool> UpdateUserRoleAsync(string userId, string role)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/profiles?id=eq.{userId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var payload = new { role = role };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"UpdateUserRoleAsync Error: {ex.Message}");
            }
            return false;
        }

        // --- Event Logs: 로그 목록 가져오기 ---
        public static async Task<List<EventLogItem>?> GetEventLogsAsync(int limit = 50)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/event_logs?order=created_at.desc&limit={limit}";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        return JsonSerializer.Deserialize<List<EventLogItem>>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetEventLogsAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- Simulation: 플래그 가져오기 ---
        public static async Task<SimulationTriggers?> GetSimulationTriggersAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.1&select=force_hot_event,force_cold_event,force_hungry_event,force_pressure_event";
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
                                var item = root[0];
                                return new SimulationTriggers
                                {
                                    ForceHotEvent = item.GetProperty("force_hot_event").GetBoolean(),
                                    ForceColdEvent = item.GetProperty("force_cold_event").GetBoolean(),
                                    ForceHungryEvent = item.GetProperty("force_hungry_event").GetBoolean(),
                                    ForcePressureEvent = item.GetProperty("force_pressure_event").GetBoolean()
                                };
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetSimulationTriggersAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- Simulation: 플래그 업데이트 ---
        public static async Task UpdateSimulationTriggerAsync(string fieldName, bool value)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.1";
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

        public static async Task<AdminSettings?> GetAdminSettingsAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/admin_settings?id=eq.1&select=*";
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
                                return JsonSerializer.Deserialize<AdminSettings>(root[0].GetRawText());
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching admin settings: {ex.Message}");
            }
            return null;
        }

        public static async Task<bool> UpdateAdminSettingsAsync(double tempHot, double tempCold, double vibeMax, double pressMax)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/admin_settings?id=eq.1";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var payload = new
                    {
                        temp_hot = tempHot,
                        temp_cold = tempCold,
                        vibe_max = vibeMax,
                        press_max = pressMax
                    };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating admin settings: {ex.Message}");
                return false;
            }
        }
        // --- Collar State: 전원 상태 읽기 ---
        public static async Task<bool> GetCollarPowerAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/collar_state?id=eq.1&select=collar_power";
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
                                return root[0].GetProperty("collar_power").GetBoolean();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetCollarPowerAsync Error: {ex.Message}");
            }
            return false; // 테이블 없거나 오류 시 false 반환
        }

        // --- Sensor History ---
        public static async Task<List<SensorHistory>> GetSensorHistoryAsync(int days = 1)
        {
            var results = new List<SensorHistory>();
            try
            {
                var pastDate = DateTime.UtcNow.AddDays(-days).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                string requestUrl = $"{SupabaseUrl}/rest/v1/sensor_history?created_at=gte.{pastDate}&order=created_at.asc";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        var data = JsonSerializer.Deserialize<List<SensorHistory>>(json);
                        if (data != null) results = data;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetSensorHistory Error: {ex.Message}");
            }
            return results;
        }
    }
}
