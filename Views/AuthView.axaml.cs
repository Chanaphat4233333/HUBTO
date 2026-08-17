using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using MySocketApp.ViewModels;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MySocketApp.Views
{
    public partial class AuthView : UserControl
    {
        private Process? _authProcess;
        private CancellationTokenSource? _cts;

        public AuthView()
        {
            InitializeComponent();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            StartAuthProcess();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            StopAuthProcess();
            base.OnDetachedFromVisualTree(e);
        }

        private void StartAuthProcess()
        {
            StopAuthProcess();
            _cts = new CancellationTokenSource();

            var psi = new ProcessStartInfo
            {
                FileName = "python3",
                Arguments = "auth_helper.py",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = "/home/chanaphat/MySocketApp"
            };

            try
            {
                _authProcess = Process.Start(psi);
                if (_authProcess == null)
                {
                    Console.WriteLine("Failed to start auth_helper.py: Process.Start returned null.");
                    return;
                }

                var token = _cts.Token;
                Task.Run(() => ReadProcessOutputAsync(_authProcess, token), token);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to start auth process: {ex.Message}");
            }
        }

        private void StopAuthProcess()
        {
            _cts?.Cancel();
            _cts = null;

            if (_authProcess != null)
            {
                try
                {
                    if (!_authProcess.HasExited)
                    {
                        _authProcess.Kill();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error killing auth process: {ex.Message}");
                }
                _authProcess.Dispose();
                _authProcess = null;
            }
        }

        private async Task ReadProcessOutputAsync(Process process, CancellationToken token)
        {
            var reader = process.StandardOutput;

            // Read standard error in the background to assist with debugging
            _ = Task.Run(async () =>
            {
                var errReader = process.StandardError;
                string? errLine;
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        errLine = await errReader.ReadLineAsync();
                        if (errLine == null) break;
                        Console.WriteLine($"[auth_helper.py error] {errLine}");
                    }
                    catch
                    {
                        break;
                    }
                }
            });

            string? line;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    line = await reader.ReadLineAsync();
                    if (line == null) break;
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    try
                    {
                        var msg = JsonSerializer.Deserialize<AuthMessage>(line);
                        if (msg != null)
                        {
                            Dispatcher.UIThread.Post(() => UpdateUI(msg));
                        }
                    }
                    catch (JsonException ex)
                    {
                        Console.WriteLine($"[auth_helper.py raw output] {line}");
                        Console.WriteLine($"JSON parse error: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading process output: {ex.Message}");
            }
        }

        private void UpdateUI(AuthMessage msg)
        {
            if (!string.IsNullOrEmpty(msg.error))
            {
                SubtitleText.Text = $"Error: {msg.error}";
                StatusBadge.Background = new SolidColorBrush(Color.Parse("#EF4444"));
                StatusBadgeText.Text = "ERROR";
                return;
            }

            // 1. Update Camera Stream Frame
            if (!string.IsNullOrEmpty(msg.frame))
            {
                var bitmap = Base64ToBitmap(msg.frame);
                if (bitmap != null)
                {
                    CameraImage.Source = bitmap;
                    CameraPlaceholder.IsVisible = false;
                }
            }

            // 2. Set dynamic border color based on liveness 'found'
            // "กล้องที่เปิดขึ้นมาที่หน้าบ้านจะมีขอบสีเเดงก่อน (หมายถึง key 'found' ไม่ใช่ True) เเละจะเป็นสีเขียวเมื่อ 'found' เป็น True"
            bool found = msg.found ?? false;
            CameraBorder.BorderBrush = found ? new SolidColorBrush(Color.Parse("#10B981")) : new SolidColorBrush(Color.Parse("#EF4444"));

            // 3. Update Steps and labels based on the state machine
            if (msg.state == "liveness")
            {
                SubtitleText.Text = "Please position your face in the camera and blink 3 times.";
                StatusBadge.Background = new SolidColorBrush(Color.Parse("#EF4444"));
                StatusBadgeText.Text = "LOCKED";

                // Step 1 Active
                Step1StatusIcon.Background = new SolidColorBrush(Color.Parse("#3B82F6"));
                Step1IconText.Text = "1";
                Step1Detail.Text = $"Blink 3 times ({msg.total_blinks} / 3 detected)";

                // Step 2 & 3 Inactive
                Step2Grid.Opacity = 0.5;
                Step2StatusIcon.Background = new SolidColorBrush(Color.Parse("#1F2937"));
                Step2IconText.Text = "2";
                Step2Detail.Text = "Waiting for liveness check...";

                Step3Grid.Opacity = 0.5;
                Step3StatusIcon.Background = new SolidColorBrush(Color.Parse("#1F2937"));
                Step3IconText.Text = "3";
                Step3Detail.Text = "Waiting for liveness check...";
            }
            else if (msg.state == "countdown")
            {
                SubtitleText.Text = $"Liveness check complete. Aligning face: {msg.countdown}s...";
                StatusBadge.Background = new SolidColorBrush(Color.Parse("#F59E0B"));
                StatusBadgeText.Text = "HOLD";

                // Step 1 Complete
                Step1StatusIcon.Background = new SolidColorBrush(Color.Parse("#10B981"));
                Step1IconText.Text = "✓";
                Step1Detail.Text = "Blink 3 times (3 / 3 detected)";

                // Step 2 Active
                Step2Grid.Opacity = 1.0;
                Step2StatusIcon.Background = new SolidColorBrush(Color.Parse("#3B82F6"));
                Step2Detail.Text = $"Taking photo in {msg.countdown}s...";
            }
            else if (msg.state == "recognize")
            {
                SubtitleText.Text = "Processing face recognition...";
                StatusBadge.Background = new SolidColorBrush(Color.Parse("#3B82F6"));
                StatusBadgeText.Text = "VERIFYING";

                // Step 2 Complete
                Step2StatusIcon.Background = new SolidColorBrush(Color.Parse("#10B981"));
                Step2IconText.Text = "✓";
                Step2Detail.Text = "Photo captured";

                // Step 3 Active
                Step3Grid.Opacity = 1.0;
                Step3StatusIcon.Background = new SolidColorBrush(Color.Parse("#3B82F6"));
                Step3Detail.Text = "Comparing face with database...";
            }
            else if (msg.state == "success")
            {
                SubtitleText.Text = "Authorized access granted!";
                StatusBadge.Background = new SolidColorBrush(Color.Parse("#10B981"));
                StatusBadgeText.Text = "AUTHORIZED";

                // Step 3 Complete
                Step3StatusIcon.Background = new SolidColorBrush(Color.Parse("#10B981"));
                Step3IconText.Text = "✓";
                Step3Detail.Text = "Identity confirmed";

                ResultName.Text = msg.name_face;
                double confidence = msg.confidence_score ?? 0.0;
                double confidencePercent = confidence * 100.0;
                ResultConfidence.Text = $"{confidencePercent:F2}%";

                // Show welcome overlay and start 5-second countdown
                string nameFace = msg.name_face ?? "Guest";
                WelcomeSubtext.Text = $"Welcome, {nameFace}!";
                WelcomeOverlay.IsVisible = true;

                _welcomeCts?.Cancel();
                _welcomeCts = new CancellationTokenSource();
                var token = _welcomeCts.Token;

                Task.Run(async () =>
                {
                    try
                    {
                        for (int i = 5; i > 0; i--)
                        {
                            int remaining = i;
                            Dispatcher.UIThread.Post(() =>
                            {
                                CountdownText.Text = $"Entering dashboard in {remaining} second{(remaining > 1 ? "s" : "")}...";
                            });
                            await Task.Delay(1000, token);
                        }

                        Dispatcher.UIThread.Post(() =>
                        {
                            ProceedToDashboard();
                        });
                    }
                    catch (TaskCanceledException)
                    {
                        // Cancelled when user clicked OK
                    }
                });
            }
            else if (msg.state == "failed")
            {
                SubtitleText.Text = "Unauthorized: Unknown face detected. Retrying liveness...";
                StatusBadge.Background = new SolidColorBrush(Color.Parse("#EF4444"));
                StatusBadgeText.Text = "REJECTED";

                Step3StatusIcon.Background = new SolidColorBrush(Color.Parse("#EF4444"));
                Step3IconText.Text = "✗";
                Step3Detail.Text = "No registered face matched";

                ResultName.Text = "Unknown";
                double confidence = msg.confidence_score ?? 0.0;
                double confidencePercent = confidence * 100.0;
                ResultConfidence.Text = $"{confidencePercent:F2}%";
            }
        }

        private CancellationTokenSource? _welcomeCts;

        public void OnWelcomeOkClicked(object? sender, RoutedEventArgs e)
        {
            _welcomeCts?.Cancel();
            ProceedToDashboard();
        }

        private void ProceedToDashboard()
        {
            WelcomeOverlay.IsVisible = false;
            if (DataContext is MainViewModel mainVm)
            {
                mainVm.IsAuthorized = true;
                mainVm.NavigateCommand.Execute("Home");
            }
        }

        private void OnReconnectClicked(object? sender, RoutedEventArgs e)
        {
            SubtitleText.Text = "Reconnecting to servers...";
            CameraPlaceholder.IsVisible = true;

            // Reset liveness & checklist indicators
            Step1StatusIcon.Background = new SolidColorBrush(Color.Parse("#1F2937"));
            Step1IconText.Text = "1";
            Step1Detail.Text = "Blink 3 times (0 / 3 detected)";

            Step2Grid.Opacity = 0.5;
            Step2StatusIcon.Background = new SolidColorBrush(Color.Parse("#1F2937"));
            Step2IconText.Text = "2";
            Step2Detail.Text = "Waiting for liveness check...";

            Step3Grid.Opacity = 0.5;
            Step3StatusIcon.Background = new SolidColorBrush(Color.Parse("#1F2937"));
            Step3IconText.Text = "3";
            Step3Detail.Text = "Waiting for liveness check...";

            ResultName.Text = "-";
            ResultConfidence.Text = "-";

            StatusBadge.Background = new SolidColorBrush(Color.Parse("#EF4444"));
            StatusBadgeText.Text = "LOCKED";
            CameraBorder.BorderBrush = new SolidColorBrush(Color.Parse("#EF4444"));

            // Restart process
            StartAuthProcess();
        }

        private Bitmap? Base64ToBitmap(string base64String)
        {
            try
            {
                if (base64String.Contains(","))
                {
                    base64String = base64String.Split(',')[1];
                }
                byte[] bytes = Convert.FromBase64String(base64String);
                using var ms = new MemoryStream(bytes);
                return new Bitmap(ms);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Base64ToBitmap conversion error: {ex.Message}");
                return null;
            }
        }
    }

    public class AuthMessage
    {
        public string? state { get; set; }
        public bool? found { get; set; }
        public int? total_blinks { get; set; }
        public int? countdown { get; set; }
        public string? name_face { get; set; }
        public double? confidence_score { get; set; }
        public string? frame { get; set; }
        public string? error { get; set; }
    }
}
