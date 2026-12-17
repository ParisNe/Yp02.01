using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using Path = System.IO.Path;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Yp02._01.Pages
{
    /// <summary>Добавление и редактирование товара администратором.</summary>
    public partial class EditProductPage : Page
    {
        private readonly string originalArticle;
        private BitmapSource replacement;

        public EditProductPage() : this(null) { }

        /// <param name="article">Артикул выбранного товара или null при добавлении.</param>
        public EditProductPage(string article)
        {
            InitializeComponent();
            originalArticle = article;
            Title = article == null ? "Новый товар" : "Редактирование товара";
            if (MainWindow.CurrentRole != "Администратор")
            {
                IsEnabled = false;
                return;
            }
            try
            {
                var db = Core.Context;
                Category.ItemsSource = db.Categories.OrderBy(c => c.Name).ToList();
                Brand.ItemsSource = db.Brands.OrderBy(b => b.Name).ToList();
                Supplier.ItemsSource = db.Suppliers.OrderBy(s => s.Name).ToList();
                if (article == null) return;

                var p = db.Products.AsNoTracking().Single(x => x.Article == article);
                ProductId.Text = "ID товара — " + p.Id;
                ProductId.Visibility = Visibility.Visible;
                Article.Text = p.Article;
                Article.IsReadOnly = true;
                ProductName.Text = p.Title;
                Unit.Text = p.Unit;
                Description.Text = p.Description;
                Price.Text = p.Price.ToString("0.00");
                Stock.Text = p.Stock.ToString();
                Discount.Text = p.Discount.ToString();
                Category.SelectedValue = p.CategoryId;
                Brand.SelectedValue = p.BrandId;
                Supplier.SelectedValue = p.SupplierId;
                Preview.Source = ProductsPage.LoadPhoto(p.Photo) ?? ProductsPage.LoadPhoto("picture.png");
            }
            catch (Exception ex)
            {
                SaveButton.IsEnabled = false;
                MessageBox.Show("Не удалось открыть карточку. " + ex.GetBaseException().Message);
            }
        }

        private void Back(object sender, RoutedEventArgs e)
        {
            if (NavigationService.CanGoBack) NavigationService.GoBack();
            else NavigationService.Navigate(new ProductsPage());
        }

        /// <summary>Читает изображение в память, не блокируя исходный файл.</summary>
        private void Choose(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "Фотографии|*.jpg;*.jpeg;*.png;*.bmp" };
            if (dialog.ShowDialog() != true) return;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(dialog.FileName);
                image.EndInit();
                double scale = Math.Min(1.0, Math.Min(300.0 / image.PixelWidth, 200.0 / image.PixelHeight));
                replacement = image;
                if (scale < 1) replacement = new TransformedBitmap(image, new System.Windows.Media.ScaleTransform(scale, scale));
                Preview.Source = replacement;
            }
            catch (Exception) { MessageBox.Show("Не удалось прочитать изображение. Выберите другой файл."); }
        }

        /// <summary>Проверяет ввод до изменения сущности и сохраняет товар в SaleBicycles.</summary>
        private void Save(object sender, RoutedEventArgs e)
        {
            if (MainWindow.CurrentRole != "Администратор") return;
            string article = Article.Text.Trim();
            if (article == "" || ProductName.Text.Trim() == "" || Unit.Text.Trim() == "")
            { MessageBox.Show("Заполните артикул, название и единицу измерения."); return; }
            if (Category.SelectedValue == null || Brand.SelectedValue == null || Supplier.SelectedValue == null)
            { MessageBox.Show("Выберите категорию, производителя и поставщика."); return; }

            decimal price;
            int stock, discount;
            if (!decimal.TryParse(Price.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out price) || price > 9999999999.99m || Math.Round(price, 2) != price)
            { MessageBox.Show("Введите цену от нуля с точностью до копеек."); return; }
            if (!int.TryParse(Stock.Text, out stock) || stock < 0)
            { MessageBox.Show("Остаток должен быть целым числом от нуля."); return; }
            if (!int.TryParse(Discount.Text, out discount) || discount < 0 || discount > 100)
            { MessageBox.Show("Введите целую скидку от 0 до 100."); return; }

            string newFile = null;
            bool saved = false;
            try
            {
                var db = Core.Context;
                bool adding = originalArticle == null;
                if (adding && db.Products.Any(x => x.Article == article))
                { MessageBox.Show("Этот артикул уже есть в каталоге."); return; }
                var p = adding ? db.Products.Create() : db.Products.Single(x => x.Article == originalArticle);
                try
                {
                    if (adding) p.Article = article;
                    p.Title = ProductName.Text.Trim();
                    p.Unit = Unit.Text.Trim();
                    p.Description = Description.Text.Trim();
                    p.Stock = stock;
                    p.Price = price;
                    p.Discount = discount;
                    p.CategoryId = (int)Category.SelectedValue;
                    p.SupplierId = (int)Supplier.SelectedValue;
                    p.BrandId = (int)Brand.SelectedValue;
                    string oldPhoto = p.Photo;
                    if (replacement != null)
                    {
                        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images");
                        Directory.CreateDirectory(folder);
                        p.Photo = Guid.NewGuid().ToString("N") + ".png";
                        newFile = Path.Combine(folder, p.Photo);
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(replacement));
                        using (var stream = File.Create(newFile)) encoder.Save(stream);
                    }
                    if (adding) db.Products.Add(p);
                    db.SaveChanges();
                    saved = true;
                    if (replacement != null && !string.IsNullOrWhiteSpace(oldPhoto))
                    {
                        try
                        {
                            if (Path.GetFileName(oldPhoto) == oldPhoto && oldPhoto.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                                && !new[] { "picture.png", "logo.png" }.Contains(oldPhoto, StringComparer.OrdinalIgnoreCase)
                                && !db.Products.Any(x => x.Photo == oldPhoto))
                                File.Delete(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", oldPhoto));
                        }
                        catch (Exception) { MessageBox.Show("Старое фото не удалось удалить."); }
                    }
                }
                finally
                {
                    // После ошибки общий контекст не должен повторно сохранить эту запись.
                    db.Entry(p).State = EntityState.Detached;
                }
            }
            catch (Exception ex)
            {
                if (!saved && newFile != null)
                {
                    try { File.Delete(newFile); }
                    catch (Exception cleanup) { System.Diagnostics.Debug.WriteLine(cleanup); }
                }
                MessageBox.Show("Ошибка сохранения. " + ex.GetBaseException().Message);
                return;
            }
            MessageBox.Show("Товар сохранён.");
            Back(sender, e);
        }
    }
}
