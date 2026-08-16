using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Media.Imaging;
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Collections.ObjectModel;


namespace MySocketApp.Views
{
    public partial class SegmentationView : UserControl
    {
        private ObservableCollection<ImageModel> _imageList = new ObservableCollection<ImageModel>();
        private string? _currentBase64Image;

        public SegmentationView()
        {
            InitializeComponent();
            ImageCarousel.ItemsSource = _imageList;
        }
         private async void OnUploadImageClicked(object? sender, RoutedEventArgs e)
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select an Image",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg" } }
                }
            });

            if (files.Count >= 1)
            {
                try
                {
                    await using var stream = await files[0].OpenReadAsync();
                    using var memoryStream = new MemoryStream();
                    await stream.CopyToAsync(memoryStream);
                    byte[] imageBytes = memoryStream.ToArray();
                    
                    _currentBase64Image = Convert.ToBase64String(imageBytes);

                    // เคลียร์ข้อมูลเก่า
                    _imageList.Clear();

                    _imageList.Add(new ImageModel { Title = "Original Image", ImageData = Base64ToBitmap(_currentBase64Image) });

                    PlaceholderPanel.IsVisible = false;
                    ImageCarousel.IsVisible = true;
                    BtnPrev.IsVisible = false;
                    BtnNext.IsVisible = false;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                }
            }
        }
        private async void OnStartDetectionClicked(object? sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentBase64Image))
            {
                Console.WriteLine("Please upload an image first.");
                return;
            }

            LoadingText.Text = "Processing...";
            PlaceholderPanel.IsVisible = true;
            LoadingText.IsVisible = true;
            ImageCarousel.IsVisible = false;
            BtnPrev.IsVisible = false;
            BtnNext.IsVisible = false;

            try
            {
                await SendImageToApi(_currentBase64Image);

                if (_imageList.Count > 1)
                {
                    BtnPrev.IsVisible = true;
                    BtnNext.IsVisible = true;
                }
                
                PlaceholderPanel.IsVisible = false;
                ImageCarousel.IsVisible = true;
            }
            catch (Exception ex)
            {
                // แสดง inner exception เพื่อช่วย debug
                var inner = ex.InnerException?.Message ?? "(no inner exception)";
                Console.WriteLine($"Error during segmentation: {ex.Message}");
                Console.WriteLine($"  Inner: {inner}");

                // คืน UI กลับเป็น placeholder
                PlaceholderPanel.IsVisible = true;
                ImageCarousel.IsVisible = false;
                LoadingText.Text = $"Error: {ex.Message}";
            }
            finally
            {
                LoadingText.IsVisible = false;
            }
        }
        private async Task SendImageToApi(string base64Image)
        {
            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromMinutes(5);

            var payload = new { image_base64 = base64Image };
            var jsonPayload = JsonSerializer.Serialize(payload);

            // ใช้ ByteArrayContent เพื่อหลีกเลี่ยง stream disposal issue กับ StringContent
            var jsonBytes = Encoding.UTF8.GetBytes(jsonPayload);
            var content = new ByteArrayContent(jsonBytes);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");

            Console.WriteLine($"Sending payload size: {jsonBytes.Length / 1024} KB to http://127.0.0.1:9333/api/v1/segmentation");

            HttpResponseMessage response;
            try
            {
                response = await client.PostAsync("http://127.0.0.1:9333/api/v1/segmentation", content);
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"HTTP Request failed: {ex.Message} (StatusCode: {ex.StatusCode})");
                throw;
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("Request timed out after 5 minutes.");
                throw new Exception("Request timed out. The server took too long to respond.");
            }

            var responseString = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Response status: {response.StatusCode}");

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"Server error body: {responseString}");
                throw new Exception($"Server returned {(int)response.StatusCode} {response.StatusCode}: {responseString}");
            }

            var result = JsonSerializer.Deserialize<SegmentationApiResponse>(responseString);
            if (result != null && result.status == "success")
            {
                AddImageToList("Segmentation Image", result.full_result);
                AddImageToList("L1", result.l1);
                AddImageToList("L2", result.l2);
                AddImageToList("L3", result.l3);
                AddImageToList("L4", result.l4);
            }
            else
            {
                Console.WriteLine($"API returned non-success status in body: {responseString}");
            }
        }
        private string JsonElementToString(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Undefined || element.ValueKind == JsonValueKind.Null)
            {
                return "-";
            }
            if (element.ValueKind == JsonValueKind.String)
            {
                return element.GetString() ?? "-";
            }
            if (element.ValueKind == JsonValueKind.Array)
            {
                var items = new System.Collections.Generic.List<string>();
                foreach (var item in element.EnumerateArray())
                {
                    items.Add(item.ToString());
                }
                return string.Join(", ", items);
            }
            return element.ToString();
        }
        private void AddImageToList(string title, string? base64)
        {
            if (string.IsNullOrEmpty(base64)) return;
            var bitmap = Base64ToBitmap(base64);
            if (bitmap != null)
            {
                _imageList.Add(new ImageModel { Title = title, ImageData = bitmap });
            }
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
            catch
            {
                return null;
            }
        }
        private void OnPrevClicked(object? sender, RoutedEventArgs e) => ImageCarousel.Previous();
        private void OnNextClicked(object? sender, RoutedEventArgs e) => ImageCarousel.Next();
    }
    public class SegmentationApiResponse
    {
        public string? status { get; set; }
        public string? full_result { get; set; }
        public string? l1 { get; set; }
        public string? l2 { get; set; }
        public string? l3 { get; set; }
        public string? l4 { get; set; }
    }
}