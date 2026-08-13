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

        public ObjectDetectView()
        {
            InitializeComponent();
            ImageCarousel.ItemsSource = _imageList;
        }

        // เมื่อกดปุ่ม Upload Image
        private async void OnUploadImageClicked(object? sender, RoutedEventArgs e)
        {
            // 1. เปิดหน้าต่างเลือกไฟล์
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
                // เปลี่ยน UI เป็นสถานะกำลังโหลด
                PlaceholderPanel.IsVisible = true;
                LoadingText.IsVisible = true;
                ImageCarousel.IsVisible = false;
                BtnPrev.IsVisible = false;
                BtnNext.IsVisible = false;
                _imageList.Clear();
                TxtTHAClass.Text = "-";
                TxtStemClass.Text = "-";
                TxtCupClass.Text = "-";

                try
                {
                    // 2. อ่านไฟล์และแปลงเป็น Base64
                    await using var stream = await files[0].OpenReadAsync();
                    using var memoryStream = new MemoryStream();
                    await stream.CopyToAsync(memoryStream);
                    byte[] imageBytes = memoryStream.ToArray();
                    string base64String = Convert.ToBase64String(imageBytes);

                    // เก็บภาพต้นฉบับไว้แสดงเป็นภาพแรก
                    _imageList.Add(new ImageModel { Title = "Original Image", ImageData = Base64ToBitmap(base64String) });

                    // 3. ยิง API
                    await SendImageToApi(base64String);

                    // 4. แสดง Carousel เมื่อโหลดเสร็จ
                    if (_imageList.Count > 0)
                    {
                        PlaceholderPanel.IsVisible = false;
                        ImageCarousel.IsVisible = true;
                        BtnPrev.IsVisible = true;
                        BtnNext.IsVisible = true;
                    }
                }
                catch (Exception ex)
                {
                    // จัดการ Error (เช่น แสดง Popup หรือ TextBlock แดงๆ)
                    Console.WriteLine($"Error: {ex.Message}");
                }
                finally
                {
                    LoadingText.IsVisible = false;
                }
            }
        }

        private async Task SendImageToApi(string base64Image)
        {
            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromMinutes(2); // เผื่อโมเดลประมวลผลนาน

            // สร้าง Payload JSON
            var payload = new { image_base64 = base64Image };
            var jsonPayload = JsonSerializer.Serialize(payload);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            // ยิง Request
            var response = await client.PostAsync("http://127.0.0.1:9334/api/v1/ob-detection", content);
            
            if (response.IsSuccessStatusCode)
            {
                var responseString = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ApiResponse>(responseString);

                if (result != null && result.status == "success")
                {
                    // ทยอยแปลง Base64 ที่ได้กลับมาเป็นภาพ แล้วเพิ่มเข้า Carousel ตามลำดับ
                    AddImageToList("BBox Image", result.bbox_image64);
                    AddImageToList("THA Heatmap", result.THA_heatmap);
                    AddImageToList("Stem Heatmap", result.Stem_heatmap);
                    AddImageToList("Cup Heatmap", result.Cup_heatmap);

                    // แสดงผลลัพธ์ที่เป็นข้อความคลาสโดยตรงโดยไม่ต้องแปลง Base64 (และรองรับการแปลงค่า JSON Element ทุกรูปแบบ)
                    TxtTHAClass.Text = JsonElementToString(result.THA_class);
                    TxtStemClass.Text = JsonElementToString(result.Stem_class);
                    TxtCupClass.Text = JsonElementToString(result.Cup_class);
                }
            }
        }

        // ฟังก์ชันช่วยจัดการแปลงค่า JsonElement (รองรับ Array, String, Number, Boolean) เป็น String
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

        // ฟังก์ชันแปลง Base64 เป็น Avalonia Bitmap
        private Bitmap? Base64ToBitmap(string base64String)
        {
            try
            {
                // ตัด header (เช่น data:image/png;base64,) ออกหาก API ส่งกลับมาด้วย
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
                return null; // ถ้าภาพแปลงไม่ได้ให้ข้ามไป
            }
        }

        // ปุ่มเลื่อนภาพซ้าย
        private void OnPrevClicked(object? sender, RoutedEventArgs e)
        {
            ImageCarousel.Previous();
        }

        // ปุ่มเลื่อนภาพขวา
        private void OnNextClicked(object? sender, RoutedEventArgs e)
        {
            ImageCarousel.Next();
        }
    }

    // โมเดลสำหรับเก็บข้อมูลแต่ละภาพในสไลด์
    public class ImageModel
    {
        public string Title { get; set; } = string.Empty;
        public Bitmap? ImageData { get; set; }
    }

    // คลาสสำหรับรับค่า JSON จาก API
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