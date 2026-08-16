using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Avalonia.Threading;

namespace MySocketApp.ViewModels;

public partial class HMIViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private readonly CancellationTokenSource _cts;
    
    // Limits
    private const double ThermalLimit = 1000.0;
    private const double VibrationLimit = 200.0;
    
    // History for graphs (max 30 points)
    private readonly List<double> _thermalHistory = new();
    private readonly List<double> _vibrationHistory = new();
    private const int MaxHistoryPoints = 30;

    [ObservableProperty]
    private bool _isPlcActive = true;

    [ObservableProperty]
    private string _plcStatusText = "RUNNING";

    [ObservableProperty]
    private string _plcStatusColor = "#10B981"; // Green

    // Thermal Sensor Properties
    [ObservableProperty]
    private string _thermalStatusText = "OFFLINE";

    [ObservableProperty]
    private string _thermalStatusColor = "#6B7280";

    [ObservableProperty]
    private string _thermalValue = "-";

    [ObservableProperty]
    private string _thermalUnit = "°C";

    [ObservableProperty]
    private double _thermalUsagePercent = 0.0;

    [ObservableProperty]
    private string _thermalUsageText = "0.0%";

    [ObservableProperty]
    private string _thermalRangeColor = "#6B7280"; // Based on usage limit range

    [ObservableProperty]
    private string _thermalGraphLine = "M 0,120 L 400,120";

    [ObservableProperty]
    private string _thermalGraphArea = "M 0,120 L 400,120 L 400,120 Z";

    // Vibration Sensor Properties
    [ObservableProperty]
    private string _vibrationStatusText = "OFFLINE";

    [ObservableProperty]
    private string _vibrationStatusColor = "#6B7280";

    [ObservableProperty]
    private string _vibrationValue = "-";

    [ObservableProperty]
    private string _vibrationUnit = "mm/s";

    [ObservableProperty]
    private double _vibrationUsagePercent = 0.0;

    [ObservableProperty]
    private string _vibrationUsageText = "0.0%";

    [ObservableProperty]
    private string _vibrationRangeColor = "#6B7280"; // Based on usage limit range

    [ObservableProperty]
    private string _vibrationGraphLine = "M 0,120 L 400,120";

    [ObservableProperty]
    private string _vibrationGraphArea = "M 0,120 L 400,120 L 400,120 Z";

    public HMIViewModel()
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        _cts = new CancellationTokenSource();

        // Start background WebSocket client
        Task.Run(() => StartWebSocketAsync(_cts.Token));
    }

    private async Task StartWebSocketAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (IsPlcActive)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    PlcStatusText = "RUNNING";
                    PlcStatusColor = "#10B981"; // Green
                });

                using (var webSocket = new ClientWebSocket())
                {
                    try
                    {
                        var uri = new Uri("ws://localhost:5022/socket/v1/plc-data");
                        await webSocket.ConnectAsync(uri, token);

                        var buffer = new byte[1024 * 8];
                        while (webSocket.State == WebSocketState.Open && !token.IsCancellationRequested && IsPlcActive)
                        {
                            var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", token);
                                break;
                            }

                            if (result.MessageType == WebSocketMessageType.Text)
                            {
                                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                                var data = JsonSerializer.Deserialize<SensorPayload[]>(json, new JsonSerializerOptions
                                {
                                    PropertyNameCaseInsensitive = true
                                });

                                if (data != null)
                                {
                                    foreach (var sensor in data)
                                    {
                                        UpdateSensorData(sensor);
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception)
                    {
                        SetOfflineState();
                    }
                }
            }
            else
            {
                // PLC is powered OFF
                Dispatcher.UIThread.Post(() =>
                {
                    PlcStatusText = "POWER OFF";
                    PlcStatusColor = "#EF4444"; // Red
                });
                SetOfflineState();
            }

            // Retry/reconnect delay
            await Task.Delay(2000, token);
        }
    }

    // Automatically notifies the PLC simulator when IsPlcActive changes
    partial void OnIsPlcActiveChanged(bool value)
    {
        Task.Run(async () =>
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                var status = value ? "green" : "red";
                var payload = new { status = status };
                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                // Call set_status API in plc.py (flask running on port 9002)
                var response = await client.PostAsync("http://localhost:9002/api/status", content);
                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"Flask status API returned: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to notify PLC simulator: {ex.Message}");
            }
        });
    }

    private void UpdateSensorData(SensorPayload sensor)
    {
        Dispatcher.UIThread.Post(() =>
        {
            string name = sensor.Sensor_Name?.ToLower() ?? "";
            string status = sensor.Status?.ToLower() ?? "";
            string color = GetColorFromStatus(status);
            string statusText = status.ToUpper();

            // Try to parse the numeric value
            double parsedVal = 0.0;
            bool isNumber = double.TryParse(sensor.Value, out parsedVal);

            // Fix name matching to use lowercase "thermal" and "vibration"
            if (name.Contains("thermal"))
            {
                ThermalStatusText = statusText;
                ThermalStatusColor = color;
                ThermalValue = sensor.Value ?? "-";
                ThermalUnit = sensor.Unit ?? "°C";

                if (isNumber)
                {
                    ThermalUsagePercent = Math.Clamp((parsedVal / ThermalLimit) * 100.0, 0.0, 100.0);
                    ThermalUsageText = $"{ThermalUsagePercent:F1}%";
                    
                    // Determine range color based on usage percent
                    ThermalRangeColor = GetColorFromUsage(ThermalUsagePercent);
                    
                    UpdateGraphHistory(_thermalHistory, parsedVal, ThermalLimit, out string line, out string area);
                    ThermalGraphLine = line;
                    ThermalGraphArea = area;
                }
                else
                {
                    ThermalRangeColor = "#6B7280"; // Gray
                }
            }
            else if (name.Contains("vibration"))
            {
                VibrationStatusText = statusText;
                VibrationStatusColor = color;
                VibrationValue = sensor.Value ?? "-";
                VibrationUnit = sensor.Unit ?? "mm/s";

                if (isNumber)
                {
                    VibrationUsagePercent = Math.Clamp((parsedVal / VibrationLimit) * 100.0, 0.0, 100.0);
                    VibrationUsageText = $"{VibrationUsagePercent:F1}%";
                    
                    // Determine range color based on usage percent
                    VibrationRangeColor = GetColorFromUsage(VibrationUsagePercent);
                    
                    UpdateGraphHistory(_vibrationHistory, parsedVal, VibrationLimit, out string line, out string area);
                    VibrationGraphLine = line;
                    VibrationGraphArea = area;
                }
                else
                {
                    VibrationRangeColor = "#6B7280"; // Gray
                }
            }
        });
    }

    private void UpdateGraphHistory(List<double> history, double newValue, double limit, out string linePath, out string areaPath)
    {
        history.Add(newValue);
        if (history.Count > MaxHistoryPoints)
        {
            history.RemoveAt(0);
        }

        // Draw dimension: Width = 400, Height = 120
        double width = 400.0;
        double height = 120.0;
        
        var points = new List<string>();
        double stepX = history.Count > 1 ? width / (history.Count - 1) : width;

        for (int i = 0; i < history.Count; i++)
        {
            double x = i * stepX;
            double val = Math.Clamp(history[i], 0.0, limit);
            double y = height - (val / limit * height);
            // Slight adjustment to avoid line cutoffs
            y = Math.Clamp(y, 2.0, height - 2.0);
            points.Add($"{x:F1},{y:F1}");
        }

        linePath = "M " + string.Join(" L ", points);
        
        double finalX = (history.Count - 1) * stepX;
        areaPath = $"M 0,{height:F1} L " + string.Join(" L ", points) + $" L {finalX:F1},{height:F1} Z";
    }

    private string GetColorFromStatus(string status)
    {
        return status switch
        {
            "green" => "#10B981",   // Green
            "yellow" => "#F59E0B",  // Yellow
            "red" => "#EF4444",     // Red
            _ => "#6B7280"          // Gray
        };
    }

    // Returns color based on percentage of limit used
    private string GetColorFromUsage(double percent)
    {
        if (percent <= 60.0)
            return "#10B981"; // Green (0-60%)
        if (percent <= 85.0)
            return "#F59E0B"; // Yellow/Orange (60-85%)
        return "#EF4444";     // Red (85-100%)
    }

    private void SetOfflineState()
    {
        Dispatcher.UIThread.Post(() =>
        {
            ThermalStatusText = "OFFLINE";
            ThermalStatusColor = "#6B7280";
            ThermalValue = "-";
            ThermalUsagePercent = 0.0;
            ThermalUsageText = "0.0%";
            ThermalRangeColor = "#6B7280";

            VibrationStatusText = "OFFLINE";
            VibrationStatusColor = "#6B7280";
            VibrationValue = "-";
            VibrationUsagePercent = 0.0;
            VibrationUsageText = "0.0%";
            VibrationRangeColor = "#6B7280";
            
            // Generate flat graphs
            _thermalHistory.Clear();
            _vibrationHistory.Clear();
            ThermalGraphLine = "M 0,120 L 400,120";
            ThermalGraphArea = "M 0,120 L 400,120 L 400,120 Z";
            VibrationGraphLine = "M 0,120 L 400,120";
            VibrationGraphArea = "M 0,120 L 400,120 L 400,120 Z";
        });
    }

    public void Cleanup()
    {
        _cts.Cancel();
        _httpClient.Dispose();
    }
}

public class SensorPayload
{
    public string? Status { get; set; }
    public string? Value { get; set; }
    public string? Unit { get; set; }
    public string? Sensor_Name { get; set; }
}
