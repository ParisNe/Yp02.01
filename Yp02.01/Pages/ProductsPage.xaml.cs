using System;
using System.Collections.Generic;
using System.Data.Entity;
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
            public bool Special => Discount > 17;
            public decimal Total => Math.Round(Price * (100 - Discount) / 100m, 2, MidpointRounding.AwayFromZero);
            public string Picture => GetPicture(Photo);
        }

        public ProductsPage()
        {
            InitializeComponent();
        }

        /// <summary>Использует заглушку, если фотография отсутствует.</summary>
        internal static string GetPicture(string name)
        {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images");
            string file = Path.Combine(folder, Path.GetFileName(name ?? ""));
            return File.Exists(file) ? file : Path.Combine(folder, "picture.png");
        }

        /// <summary>Обновляет данные при возврате из редактора, сохраняя фильтры.</summary>
        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            Actions.Visibility = Admin ? Visibility.Visible : Visibility.Collapsed;
            OrdersButton.Visibility = Filters.Visibility = Staff ? Visibility.Visible : Visibility.Collapsed;
            try
            {
                var db = Core.Context;
                if (Staff && Supplier.ItemsSource == null)
                {
                    var names = db.Suppliers.Select(s => s.Name).OrderBy(n => n).ToList();
                    names.Insert(0, "Все поставщики");
                    Supplier.ItemsSource = names;
                    Supplier.SelectedIndex = 0;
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
                if (Supplier.SelectedIndex > 0)
                    result = result.Where(p => p.Supplier == (string)Supplier.SelectedItem);
                if (Sort.SelectedIndex == 1) result = result.OrderBy(p => p.Stock);
                if (Sort.SelectedIndex == 2) result = result.OrderByDescending(p => p.Stock);
            }
            ProductsList.ItemsSource = result.ToList();
            Count.Text = ProductsList.Items.Count + " из " + products.Count;
        }

        private void ShowOrders(object sender, RoutedEventArgs e)
        {
            if (Staff) NavigationService.Navigate(new OrdersPage());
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
