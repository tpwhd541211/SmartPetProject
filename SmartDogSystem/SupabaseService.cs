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

        [JsonIgnore]
        public string DogName { get; set; } = string.Empty;

        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty; // "일반사용자", "어드민대기", "관리자"

        [JsonPropertyName("pets")]
        public List<Pet>? Pets { get; set; }

        public int PetCount => Pets?.Count ?? 0;
        public string PetsSummary => Pets != null && Pets.Any() ? string.Join(", ", Pets.Select(p => p.Name)) : "없음";

        [JsonIgnore]
        public string RepresentativePetName => Pets != null && Pets.Any() ? Pets[0].Name : "없음";
    }

    public class Pet
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("owner_id")]
        public string OwnerId { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("species")]
        public string Species { get; set; } = string.Empty;

        [JsonPropertyName("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    public class DeviceModel
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("model_name")]
        public string ModelName { get; set; } = string.Empty;

        [JsonPropertyName("supported_sensors")]
        public List<string> SupportedSensors { get; set; } = new List<string>();

        [JsonPropertyName("supported_analyses")]
        public List<string> SupportedAnalyses { get; set; } = new List<string>();

        [JsonPropertyName("is_active")]
        public bool IsActive { get; set; }
    }

    public class Device
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("model_id")]
        public long ModelId { get; set; }

        [JsonPropertyName("serial_number")]
        public string SerialNumber { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;
    }

    public class PetDevice
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("pet_id")]
        public long PetId { get; set; }

        [JsonPropertyName("device_id")]
        public long DeviceId { get; set; }

        [JsonPropertyName("is_active")]
        public bool IsActive { get; set; }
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

        [JsonPropertyName("device_id")]
        public long DeviceId { get; set; }

        [JsonPropertyName("pet_id")]
        public long? PetId { get; set; }

        [JsonPropertyName("pets")]
        public Pet? Pet { get; set; }

        public string PetName => Pet?.Name ?? "미지정";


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
                string requestUrl = $"{SupabaseUrl}/rest/v1/event_logs?select=*,pets(*)&order=created_at.desc&limit={limit}";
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
        public static async Task<SimulationTriggers?> GetSimulationTriggersAsync(long deviceId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.{deviceId}&select=force_hot_event,force_cold_event,force_hungry_event,force_pressure_event";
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
        public static async Task UpdateSimulationTriggerAsync(long deviceId, string fieldName, bool value)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.{deviceId}";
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

        public static async Task<AdminSettings?> GetAdminSettingsAsync(long deviceId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/admin_settings?id=eq.{deviceId}&select=*";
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

        public static async Task<bool> UpdateAdminSettingsAsync(long deviceId, double tempHot, double tempCold, double vibeMax, double pressMax)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/admin_settings?id=eq.{deviceId}";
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
        public static async Task<bool> GetCollarPowerAsync(long deviceId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/collar_state?id=eq.{deviceId}&select=collar_power";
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
            return false;
        }

        // --- Collar State: 착용 상태 읽기 ---
        public static async Task<bool> GetCollarWearingStatusAsync(long deviceId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/collar_state?id=eq.{deviceId}&select=wearing_status";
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
                                if (root[0].TryGetProperty("wearing_status", out var wearProp) && wearProp.ValueKind != JsonValueKind.Null)
                                {
                                    return wearProp.GetBoolean();
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetCollarWearingStatusAsync Error: {ex.Message}");
            }
            return false;
        }

        // --- Sensor History ---
        public static async Task<List<SensorHistory>> GetSensorHistoryAsync(long deviceId, int days = 1)
        {
            var results = new List<SensorHistory>();
            try
            {
                var pastDate = DateTime.UtcNow.AddDays(-days).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                string requestUrl = $"{SupabaseUrl}/rest/v1/sensor_history?device_id=eq.{deviceId}&created_at=gte.{pastDate}&order=created_at.asc";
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

        // ==========================================
        // 다중 펫 및 다중 장비 API 추가
        // ==========================================
        public static async Task<List<Pet>?> GetPetsByOwnerAsync(string ownerId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/pets?owner_id=eq.{ownerId}&select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        return JsonSerializer.Deserialize<List<Pet>>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetPetsByOwnerAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<long?> CreatePetAsync(string ownerId, string name, string species)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/pets";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    request.Headers.Add("Prefer", "return=representation");

                    var payload = new { owner_id = ownerId, name = name, species = species };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string responseJson = await response.Content.ReadAsStringAsync();
                        using (var doc = JsonDocument.Parse(responseJson))
                        {
                            var array = doc.RootElement;
                            if (array.ValueKind == JsonValueKind.Array && array.GetArrayLength() > 0)
                            {
                                return array[0].GetProperty("id").GetInt64();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"CreatePetAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<Device?> GetDeviceBySerialAsync(string serialNumber)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/devices?serial_number=eq.{serialNumber}&select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        var list = JsonSerializer.Deserialize<List<Device>>(json);
                        if (list != null && list.Count > 0) return list[0];
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetDeviceBySerialAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<bool> BindDeviceToPetAsync(long petId, long deviceId)
        {
            try
            {
                // 1. 기존 연결들 비활성화
                string patchUrl = $"{SupabaseUrl}/rest/v1/pet_devices?pet_id=eq.{petId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, patchUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    var payload = new { is_active = false };
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    await _httpClient.SendAsync(request);
                }

                // 2. 신규 연결 삽입
                string postUrl = $"{SupabaseUrl}/rest/v1/pet_devices";
                using (var request = new HttpRequestMessage(HttpMethod.Post, postUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    var payload = new { pet_id = petId, device_id = deviceId, is_active = true };
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    var response = await _httpClient.SendAsync(request);
                    
                    if (response.IsSuccessStatusCode)
                    {
                        // 장비의 상태를 '사용중'으로 변경
                        string devicePatchUrl = $"{SupabaseUrl}/rest/v1/devices?id=eq.{deviceId}";
                        using (var devReq = new HttpRequestMessage(HttpMethod.Patch, devicePatchUrl))
                        {
                            devReq.Headers.Add("apikey", SupabaseKey);
                            devReq.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                            var devPayload = new { status = "사용중" };
                            devReq.Content = new StringContent(JsonSerializer.Serialize(devPayload), Encoding.UTF8, "application/json");
                            await _httpClient.SendAsync(devReq);
                        }
                        
                        // 기기 초기 설정 정보가 존재하지 않는 경우 기본 레코드 삽입
                        await InitializeDeviceConfigAsync(deviceId);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"BindDeviceToPetAsync Error: {ex.Message}");
            }
            return false;
        }

        private static async Task InitializeDeviceConfigAsync(long deviceId)
        {
            try
            {
                // collar_state upsert
                string urlCollar = $"{SupabaseUrl}/rest/v1/collar_state";
                using (var req = new HttpRequestMessage(HttpMethod.Post, urlCollar))
                {
                    req.Headers.Add("apikey", SupabaseKey);
                    req.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    req.Headers.Add("Prefer", "resolution=merge-duplicates");
                    var payload = new { id = deviceId, collar_power = false };
                    req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    await _httpClient.SendAsync(req);
                }

                // admin_settings upsert
                string urlSettings = $"{SupabaseUrl}/rest/v1/admin_settings";
                using (var req = new HttpRequestMessage(HttpMethod.Post, urlSettings))
                {
                    req.Headers.Add("apikey", SupabaseKey);
                    req.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    req.Headers.Add("Prefer", "resolution=merge-duplicates");
                    var payload = new { id = deviceId, temp_hot = 30.0, temp_cold = 18.0, vibe_max = 4000.0, press_max = 2000.0 };
                    req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    await _httpClient.SendAsync(req);
                }

                // simulation_triggers upsert
                string urlTriggers = $"{SupabaseUrl}/rest/v1/simulation_triggers";
                using (var req = new HttpRequestMessage(HttpMethod.Post, urlTriggers))
                {
                    req.Headers.Add("apikey", SupabaseKey);
                    req.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    req.Headers.Add("Prefer", "resolution=merge-duplicates");
                    var payload = new { id = deviceId, force_hot_event = false, force_cold_event = false, force_hungry_event = false, force_pressure_event = false };
                    req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    await _httpClient.SendAsync(req);
                }
            }
            catch {}
        }

        public static async Task<Device?> GetActiveDeviceForPetAsync(long petId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/pet_devices?pet_id=eq.{petId}&is_active=eq.true&select=*,devices(*)";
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
                                if (first.TryGetProperty("devices", out var devProp) && devProp.ValueKind != JsonValueKind.Null)
                                {
                                    return JsonSerializer.Deserialize<Device>(devProp.GetRawText());
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetActiveDeviceForPetAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<List<DeviceModel>?> GetDeviceModelsAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/device_models?is_active=eq.true&select=*";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        return JsonSerializer.Deserialize<List<DeviceModel>>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetDeviceModelsAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<bool> CreateDeviceAsync(long modelId, string serialNumber)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/devices";
                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var payload = new { model_id = modelId, serial_number = serialNumber, status = "미등록" };
                    string json = JsonSerializer.Serialize(payload);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"CreateDeviceAsync Error: {ex.Message}");
                return false;
            }
        }

        public static async Task<List<Device>?> GetAllDevicesAsync()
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
                        return JsonSerializer.Deserialize<List<Device>>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetAllDevicesAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<List<UserProfile>?> GetAllProfilesAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/profiles?select=*,pets(*)";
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
                Console.WriteLine($"GetAllProfilesAsync Error: {ex.Message}");
            }
            return null;
        }

        public static async Task<bool> DeleteUserProfileAsync(string userId)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/profiles?id=eq.{userId}";
                using (var request = new HttpRequestMessage(HttpMethod.Delete, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"DeleteUserProfileAsync Error: {ex.Message}");
            }
            return false;
        }

        // --- 펫 삭제 API ---
        public static async Task<bool> DeletePetAsync(long petId)
        {
            try
            {
                // 1. 해당 펫이 가지고 있던 액티브 디바이스 확인 및 연동 끊기
                var activeDevice = await GetActiveDeviceForPetAsync(petId);
                if (activeDevice != null)
                {
                    await UnbindDeviceFromPetAsync(petId, activeDevice.Id);
                }

                // 2. 펫 데이터 삭제
                string requestUrl = $"{SupabaseUrl}/rest/v1/pets?id=eq.{petId}";
                using (var request = new HttpRequestMessage(HttpMethod.Delete, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"DeletePetAsync Error: {ex.Message}");
            }
            return false;
        }

        // --- 기기 연동 해제 API ---
        public static async Task<bool> UnbindDeviceFromPetAsync(long petId, long deviceId)
        {
            try
            {
                // 1. pet_devices에서 is_active = false 로 업데이트
                string patchUrl = $"{SupabaseUrl}/rest/v1/pet_devices?pet_id=eq.{petId}&device_id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, patchUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    var payload = new { is_active = false };
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    await _httpClient.SendAsync(request);
                }

                // 2. devices 테이블에서 해당 기기의 status를 '미등록'으로 업데이트
                string devicePatchUrl = $"{SupabaseUrl}/rest/v1/devices?id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, devicePatchUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    var payload = new { status = "미등록" };
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"UnbindDeviceFromPetAsync Error: {ex.Message}");
            }
            return false;
        }

        // --- 특정 디바이스 이벤트 로그 조회 API ---
        public static async Task<List<EventLogItem>?> GetEventLogsByDeviceAsync(long deviceId, int limit = 50)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/event_logs?device_id=eq.{deviceId}&select=*,pets(*)&order=created_at.desc&limit={limit}";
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
                Console.WriteLine($"GetEventLogsByDeviceAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- 특정 반려견 이벤트 로그 조회 API ---
        public static async Task<List<EventLogItem>?> GetEventLogsByPetAsync(long petId, int limit = 50)
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/event_logs?pet_id=eq.{petId}&select=*,pets(*)&order=created_at.desc&limit={limit}";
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
                Console.WriteLine($"GetEventLogsByPetAsync Error: {ex.Message}");
            }
            return null;
        }

        // --- 전체 반려견 목록 가져오기 API ---
        public static async Task<List<Pet>?> GetAllPetsAsync()
        {
            try
            {
                string requestUrl = $"{SupabaseUrl}/rest/v1/pets?select=*&order=name.asc";
                using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync();
                        return JsonSerializer.Deserialize<List<Pet>>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetAllPetsAsync Error: {ex.Message}");
            }
            return null;
        }


        // --- 디바이스 삭제 API ---
        public static async Task<bool> DeleteDeviceAsync(long deviceId)
        {
            try
            {
                // 1. pet_devices 매핑 끊기
                string patchUrl = $"{SupabaseUrl}/rest/v1/pet_devices?device_id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Patch, patchUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    var payload = new { is_active = false };
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    await _httpClient.SendAsync(request);
                }

                // 2. collar_state 삭제
                string collarUrl = $"{SupabaseUrl}/rest/v1/collar_state?id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Delete, collarUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    await _httpClient.SendAsync(request);
                }

                // 3. admin_settings 삭제
                string settingsUrl = $"{SupabaseUrl}/rest/v1/admin_settings?id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Delete, settingsUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    await _httpClient.SendAsync(request);
                }

                // 4. simulation_triggers 삭제
                string triggersUrl = $"{SupabaseUrl}/rest/v1/simulation_triggers?id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Delete, triggersUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");
                    await _httpClient.SendAsync(request);
                }

                // 5. devices 테이블에서 삭제
                string requestUrl = $"{SupabaseUrl}/rest/v1/devices?id=eq.{deviceId}";
                using (var request = new HttpRequestMessage(HttpMethod.Delete, requestUrl))
                {
                    request.Headers.Add("apikey", SupabaseKey);
                    request.Headers.Add("Authorization", $"Bearer {SupabaseKey}");

                    var response = await _httpClient.SendAsync(request);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"DeleteDeviceAsync Error: {ex.Message}");
            }
            return false;
        }
    }
}
