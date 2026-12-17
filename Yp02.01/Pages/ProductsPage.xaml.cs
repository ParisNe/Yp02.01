using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Yp02._01;
using Yp02._01.Pages;
using File = System.IO.File;
using Path = System.IO.Path;

namespace Yp02._01.Pages
{
    /// <summary>Каталог с доступом к операциям по роли пользователя.</summary>
    public partial class ProductsPage : Page
    {
        private bool Admin => MainWindow.CurrentRole == "Администратор";
        private bool Staff => Admin || MainWindow.CurrentRole == "Менеджер";
        private List<Card> products;

        // Данные для карточек не меняют сущности в контексте EF.
        private class Card
        {
            public string Article { get; set; }
            public string Title { get; set; }
            public string Unit { get; set; }
            public string Description { get; set; }
            public string Category { get; set; }
            public string Supplier { get; set; }
            public string Brand { get; set; }
            public string Photo { get; set; }
            public decimal Price { get; set; }
            public int Discount { get; set; }
            public int Stock { get; set; }
            public bool Special => Stock > 0 && Discount > 15;
            public decimal Total => Math.Round(Price * (100 - Discount) / 100m, 2, MidpointRounding.AwayFromZero);
            public BitmapImage Picture { get; set; }
            public string PhotoNote { get; set; }
            public string Availability => Stock == 0 ? "Нет в наличии" : "На складе — " + Stock + " " + Unit;
        }

        public ProductsPage()
        {
            InitializeComponent();
        }

        /// <summary>Читает фотографию из папки приложения или из ресурсов WPF.</summary>
        /// <param name="name">Имя файла из Products.Photo.</param>
        /// <returns>Декодированное изображение либо null, если оно недоступно.</returns>
        internal static BitmapImage LoadPhoto(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string file;
            try { file = Path.GetFileName(name.Trim()); }
            catch (ArgumentException) { return null; }
            if (string.IsNullOrWhiteSpace(file)) return null;

            // В Excel указано .jpg, в архиве те же изображения имеют формат PNG.
            string stem = Path.GetFileNameWithoutExtension(file);
            var variants = new[] { file, stem + ".png", stem + ".jpg", stem + ".jpeg" };
            foreach (string candidate in variants.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string disk = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", candidate);
                foreach (bool resource in new[] { false, true })
                {
                    try
                    {
                        if (!resource && !File.Exists(disk)) continue;
                        var uri = new Uri("pack://application:,,,/images/" + Uri.EscapeDataString(candidate));
                        var info = resource ? Application.GetResourceStream(uri) : null;
                        if (resource && info == null) continue;
                        using (var stream = resource ? info.Stream : File.OpenRead(disk))
                        {
                            var photo = new BitmapImage();
                            photo.BeginInit();
                            photo.CacheOption = BitmapCacheOption.OnLoad;
                            photo.StreamSource = stream;
                            photo.EndInit();
                            photo.Freeze();
                            return photo;
                        }
                    }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(candidate + " — " + ex.Message); }
                }
            }
            return null;
        }

        /// <summary>Открывает карточку выбранного товара для любой роли.</summary>
        private void ViewProduct(object sender, RoutedEventArgs e)
        {
            var card = ((FrameworkElement)sender).DataContext as Card;
            if (card == null) return;
            ProductsList.SelectedItem = card;
            DetailPanel.DataContext = card;
            BrowsePanel.Visibility = Visibility.Collapsed;
            DetailPanel.Visibility = Visibility.Visible;
            e.Handled = true;
        }

        private void DoubleProduct(object sender, RoutedEventArgs e)
        {
            if (Admin) Edit(sender, e);
            else ViewProduct(sender, e);
        }

        private void CloseProduct(object sender, RoutedEventArgs e)
        {
            DetailPanel.Visibility = Visibility.Collapsed;
            DetailPanel.DataContext = null;
            BrowsePanel.Visibility = Visibility.Visible;
            ProductsList.Focus();
        }

        /// <summary>Обновляет данные при возврате из редактора, сохраняя фильтры.</summary>
        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            Actions.Visibility = Admin ? Visibility.Visible : Visibility.Collapsed;
            Filters.Visibility = Staff ? Visibility.Visible : Visibility.Collapsed;
            OrdersButton.Content = OrdersPage.IsCustomer ? "Мои заказы" : "Заказы";
            OrdersButton.Visibility = OrdersPage.CanView ? Visibility.Visible : Visibility.Collapsed;
            try
            {
                var db = Core.Context;
                if (Staff && DiscountFilter.ItemsSource == null)
                {
                    DiscountFilter.ItemsSource = new[] { "Все диапазоны", "0–11,99%", "12–18,99%", "19% и более" };
                    DiscountFilter.SelectedIndex = 0;
                }

                products = (from p in db.Products
                            join s in db.Suppliers on p.SupplierId equals s.Id
                            join b in db.Brands on p.BrandId equals b.Id
                            join c in db.Categories on p.CategoryId equals c.Id
                            orderby p.Title
                            select new Card
                            {
                                Article = p.Article,
                                Title = p.Title,
                                Description = p.Description,
                                Price = p.Price,
                                Discount = p.Discount,
                                Stock = p.Stock,
                                Unit = p.Unit,
                                Photo = p.Photo,
                                Category = c.Name,
                                Supplier = s.Name,
                                Brand = b.Name
                            }).ToList();
                BitmapImage placeholder = LoadPhoto("picture.png");
                foreach (var card in products)
                {
                    card.Picture = LoadPhoto(card.Photo);
                    if (card.Picture == null)
                    {
                        card.Picture = placeholder;
                        card.PhotoNote = "Фото недоступно";
                    }
                }
                Filter(null, null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось загрузить каталог. " + ex.GetBaseException().Message);
            }
        }

        /// <summary>Каждое слово запроса должно встречаться хотя бы в одном поле.</summary>
        private void Filter(object sender, RoutedEventArgs e)
        {
            if (products == null) return;
            IEnumerable<Card> result = products;
            if (Staff)
            {
                foreach (string word in Search.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    result = result.Where(p => string.Join(" ", p.Article, p.Title, p.Description,
                        p.Unit, p.Category, p.Brand, p.Supplier, p.Price, p.Stock, p.Discount, p.Total)
                        .IndexOf(word, StringComparison.CurrentCultureIgnoreCase) >= 0);
                }
                if (DiscountFilter.SelectedIndex == 1) result = result.Where(p => p.Discount < 12);
                if (DiscountFilter.SelectedIndex == 2) result = result.Where(p => p.Discount >= 12 && p.Discount < 19);
                if (DiscountFilter.SelectedIndex == 3) result = result.Where(p => p.Discount >= 19);
                if (Sort.SelectedIndex == 1) result = result.OrderBy(p => p.Stock);
                if (Sort.SelectedIndex == 2) result = result.OrderByDescending(p => p.Stock);
                if (Sort.SelectedIndex == 3) result = result.OrderBy(p => p.Price);
                if (Sort.SelectedIndex == 4) result = result.OrderByDescending(p => p.Price);
                if (Sort.SelectedIndex == 5) result = result.OrderBy(p => p.Discount);
                if (Sort.SelectedIndex == 6) result = result.OrderByDescending(p => p.Discount);
            }
            ProductsList.ItemsSource = result.ToList();
            Count.Text = ProductsList.Items.Count + " из " + products.Count;
        }

        private void ShowOrders(object sender, RoutedEventArgs e)
        {
            if (OrdersPage.CanView) NavigationService.Navigate(new OrdersPage());
        }

        private void Add(object sender, RoutedEventArgs e)
        {
            if (Admin) NavigationService.Navigate(new EditProductPage());
        }

        private void Edit(object sender, RoutedEventArgs e)
        {
            if (!Admin) return;
            var card = ProductsList.SelectedItem as Card;
            if (card == null) { MessageBox.Show("Выберите товар."); return; }
            NavigationService.Navigate(new EditProductPage(card.Article));
        }

        /// <summary>Связанные с заказами товары защищены проверкой и внешним ключом.</summary>
        private void Delete(object sender, RoutedEventArgs e)
        {
            if (!Admin) return;
            string article = ProductsList.SelectedValue as string;
            if (article == null) { MessageBox.Show("Выберите товар."); return; }
            try
            {
                var db = Core.Context;
                if (db.OrderItems.Any(i => i.Article == article))
                {
                    MessageBox.Show("Товар входит в заказ. Удаление невозможно.");
                    return;
                }
                if (MessageBox.Show("Удалить товар " + article + "?", "Каталог",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                var product = db.Products.SingleOrDefault(p => p.Article == article);
                if (product != null)
                {
                    db.Products.Remove(product);
                    try { db.SaveChanges(); }
                    finally { db.Entry(product).State = EntityState.Detached; }
                }
                Page_Loaded(null, null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Удаление не выполнено. " + ex.GetBaseException().Message);
            }
        }
    }
}
