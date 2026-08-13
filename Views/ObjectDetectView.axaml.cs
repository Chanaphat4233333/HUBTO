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
    public partial class ObjectDetectView : UserControl
    {
        // สร้าง Collection สำหรับเก็บรายการภาพที่จะแสดงใน Carousel
        private ObservableCollection<ImageModel> _imageList = new ObservableCollection<ImageModel>();
        
        // ตัวแปรสำหรับเก็บ Base64 ของภาพที่ถูกอัปโหลด เพื่อรอปุ่ม Start Detection เรียกใช้
        private string? _currentBase64Image;

        public ObjectDetectView()
        {
            InitializeComponent();
            ImageCarousel.ItemsSource = _imageList;
        }

        // 1. เมื่อกดปุ่ม Upload Image (ทำหน้าที่แค่เลือกไฟล์, แปลง Base64 และแสดงภาพต้นฉบับ)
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
                    // อ่านไฟล์และแปลงเป็น Base64
                    await using var stream = await files[0].OpenReadAsync();
                    using var memoryStream = new MemoryStream();
                    await stream.CopyToAsync(memoryStream);
                    byte[] imageBytes = memoryStream.ToArray();
                    
                    // เก็บค่า Base64 ไว้ในตัวแปรของคลาส เพื่อรอให้ปุ่ม Start Detection นำไปใช้
                    _currentBase64Image = Convert.ToBase64String(imageBytes);

                    // เคลียร์ข้อมูลเก่า
                    _imageList.Clear();
                    TxtTHAClass.Text = "-";
                    TxtStemClass.Text = "-";
                    TxtCupClass.Text = "-";

                    // เก็บภาพต้นฉบับไว้แสดงเป็นภาพแรก
                    _imageList.Add(new ImageModel { Title = "Original Image", ImageData = Base64ToBitmap(_currentBase64Image) });

                    // อัปเดต UI ให้แสดงแค่ภาพต้นฉบับ (ยังไม่แสดงปุ่มเลื่อนเพราะมีภาพเดียว)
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

        // 2. เมื่อกดปุ่ม Start Detection (นำ Base64 ที่เก็บไว้ยิง API)
        private async void OnStartDetectionClicked(object? sender, RoutedEventArgs e)
        {
            // ตรวจสอบว่ามีการอัปโหลดภาพหรือยัง
            if (string.IsNullOrEmpty(_currentBase64Image))
            {
                Console.WriteLine("Please upload an image first.");
                return;
            }

            // เปลี่ยน UI เป็นสถานะกำลังประมวลผล
            LoadingText.Text = "Processing...";
            PlaceholderPanel.IsVisible = true;
            LoadingText.IsVisible = true;
            ImageCarousel.IsVisible = false;
            BtnPrev.IsVisible = false;
            BtnNext.IsVisible = false;

            try
            {
                // ยิง API ด้วย Base64 ที่เก็บไว้
                await SendImageToApi(_currentBase64Image);

                // หากมีภาพมากกว่า 1 (Original + ภาพจาก API) ให้แสดงปุ่มเลื่อน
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
                Console.WriteLine($"Error during detection: {ex.Message}");
            }
            finally
            {
                LoadingText.IsVisible = false;
            }
        }

        // 3. ฟังก์ชันสำหรับยิง API 
        private async Task SendImageToApi(string base64Image)
        {
            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromMinutes(2);

            var payload = new { image_base64 = base64Image };
            var jsonPayload = JsonSerializer.Serialize(payload);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            var response = await client.PostAsync("http://127.0.0.1:9334/api/v1/ob-detection", content);
            
            if (response.IsSuccessStatusCode)
            {
                var responseString = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ApiResponse>(responseString);

                if (result != null && result.status == "success")
                {
                    AddImageToList("BBox Image", result.bbox_image64);
                    AddImageToList("THA Heatmap", result.THA_heatmap);
                    AddImageToList("Stem Heatmap", result.Stem_heatmap);
                    AddImageToList("Cup Heatmap", result.Cup_heatmap);

                    TxtTHAClass.Text = JsonElementToString(result.THA_class);
                    TxtStemClass.Text = JsonElementToString(result.Stem_class);
                    TxtCupClass.Text = JsonElementToString(result.Cup_class);
                }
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

    public class ImageModel
    {
        public string Title { get; set; } = string.Empty;
        public Bitmap? ImageData { get; set; }
    }

    public class ApiResponse
    {
        public string? status { get; set; }
        public string? bbox_image64 { get; set; }
        public string? THA_heatmap { get; set; }
        public JsonElement THA_class { get; set; }
        public string? Stem_heatmap { get; set; }
        public JsonElement Stem_class { get; set; }
        public string? Cup_heatmap { get; set; }
        public JsonElement Cup_class { get; set; }
    }
}