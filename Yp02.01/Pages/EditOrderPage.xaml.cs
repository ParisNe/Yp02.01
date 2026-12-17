using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
using Path = System.IO.Path;

namespace Yp02._01.Pages
{
    /// <summary>Создание и редактирование заказа администратором.</summary>
    public partial class EditOrderPage : Page
    {
        private readonly int? orderId;
        private readonly ObservableCollection<Line> items = new ObservableCollection<Line>();
        private bool Admin => MainWindow.CurrentRole == "Администратор";

        // Изменения хранятся в форме до нажатия кнопки сохранения.
        private class Line
        {
            public string Article { get; set; }
            public string Title { get; set; }
            public int Quantity { get; set; }
        }

        public EditOrderPage() : this(null) { }

        /// <summary>Открывает пустую форму или загружает существующий заказ.</summary>
        /// <param name="id">Номер заказа. Для нового заказа передаётся null.</param>
        public EditOrderPage(int? id)
        {
            InitializeComponent();
            orderId = id;
            Title = Heading.Text = id.HasValue ? "Заказ № " + id : "Новый заказ";
            if (!Admin) { Form.IsEnabled = false; return; }
            try
            {
                var db = Core.Context;
                int originalBuyer = id.HasValue ? db.Orders.Where(o => o.Id == id.Value).Select(o => o.ClientId).Single() : 0;
                Client.ItemsSource = (from u in db.Users
                                      join r in db.Roles on u.RoleId equals r.Id
                                      where r.Name == "Авторизированный клиент" || r.Name == "Авторизованный клиент" || u.Id == originalBuyer
                                      orderby u.FullName
                                      select new { u.Id, u.FullName }).ToList();
                Point.ItemsSource = db.Points.OrderBy(p => p.Name).Select(p => new { p.Id, p.Name }).ToList();
                var statuses = db.Statuses.OrderBy(s => s.Name).Select(s => new { s.Id, s.Name }).ToList();
                Status.ItemsSource = statuses;
                Status.SelectedItem = statuses.FirstOrDefault(s => s.Name.Trim() == "Новый");
                Product.ItemsSource = db.Products.OrderBy(p => p.Title)
                    .Select(p => new { p.Article, Label = p.Article + " — " + p.Title }).ToList();
                Lines.ItemsSource = items;
                if (id.HasValue) LoadOrder(id.Value);
                else Ordered.SelectedDate = Delivery.SelectedDate = DateTime.Today;
                SaveButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Form.IsEnabled = false;
                MessageBox.Show("Не удалось загрузить данные заказа. " + ex.GetBaseException().Message);
            }
        }

        /// <summary>Получает данные заказа и названия товаров из базы.</summary>
        private void LoadOrder(int id)
        {
            var db = Core.Context;
            var order = db.Orders.Where(o => o.Id == id)
                .Select(o => new { o.ClientId, o.PointId, o.StatusId, o.Ordered, o.Delivery, o.PickupCode })
                .SingleOrDefault();
            if (order == null) throw new InvalidOperationException("Заказ уже удалён.");
            Client.SelectedValue = order.ClientId;
            Point.SelectedValue = order.PointId;
            Status.SelectedValue = order.StatusId;
            Ordered.SelectedDate = order.Ordered;
            Delivery.SelectedDate = order.Delivery;
            Code.Text = order.PickupCode.ToString();
            if (!order.Ordered.HasValue)
                Warning.Text = "В исходных данных нет корректной даты. Уточните дату заказа перед сохранением.";

            var rows = (from i in db.OrderItems
                        join p in db.Products on i.Article equals p.Article
                        where i.OrderId == id
                        orderby i.Article
                        select new { i.Article, p.Title, i.Quantity }).ToList();
            foreach (var row in rows)
                items.Add(new Line { Article = row.Article, Title = row.Title, Quantity = row.Quantity });
        }

        private void InvalidDate(object sender, DatePickerDateValidationErrorEventArgs e)
        {
            e.ThrowException = false;
            ((DatePicker)sender).SelectedDate = null;
            MessageBox.Show("Выберите дату в календаре или введите её в формате ДД.ММ.ГГГГ.");
        }

        private void SelectLine(object sender, SelectionChangedEventArgs e)
        {
            var line = Lines.SelectedItem as Line;
            if (line == null) return;
            Product.SelectedValue = line.Article;
            Quantity.Text = line.Quantity.ToString();
        }

        private void ProductChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ApplyButton == null) return;
            string article = Product.SelectedValue as string;
            var line = items.FirstOrDefault(i => i.Article == article);
            ApplyButton.Content = line == null ? "Добавить" : "Изменить";
            Quantity.Text = line == null ? "1" : line.Quantity.ToString();
            if (Lines.SelectedItem != line) Lines.SelectedItem = line;
        }

        /// <summary>Один артикул встречается в заказе только один раз.</summary>
        private void ApplyLine(object sender, RoutedEventArgs e)
        {
            if (!Admin) return;
            string article = Product.SelectedValue as string;
            int quantity;
            if (article == null || !int.TryParse(Quantity.Text, out quantity) || quantity <= 0)
            {
                MessageBox.Show("Выберите товар и укажите целое количество от 1.");
                return;
            }
            try
            {
                string title = Core.Context.Products.Where(p => p.Article == article)
                    .Select(p => p.Title).SingleOrDefault();
                if (title == null) { MessageBox.Show("Товар больше не доступен."); return; }
                var existing = items.FirstOrDefault(i => i.Article == article);
                var line = new Line { Article = article, Title = title, Quantity = quantity };
                if (existing == null) items.Add(line);
                else items[items.IndexOf(existing)] = line;
                ResetSelection();
            }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message); }
        }

        private void ResetSelection()
        {
            Lines.SelectedItem = null;
            Product.SelectedIndex = -1;
            Quantity.Text = "1";
            ApplyButton.Content = "Добавить";
        }

        private void RemoveLine(object sender, RoutedEventArgs e)
        {
            if (!Admin) return;
            var line = Lines.SelectedItem as Line;
            if (line == null) { MessageBox.Show("Выберите строку в составе заказа."); return; }
            items.Remove(line);
            ResetSelection();
        }

        /// <summary>Проверяет поля и записывает заказ и все позиции одной транзакцией EF6.</summary>
        private void Save(object sender, RoutedEventArgs e)
        {
            if (!Admin || !SaveButton.IsEnabled) return;
            if (Client.SelectedValue == null || Point.SelectedValue == null || Status.SelectedValue == null)
            { MessageBox.Show("Выберите клиента, пункт выдачи и статус."); return; }
            if (!Ordered.SelectedDate.HasValue || !Delivery.SelectedDate.HasValue ||
                Delivery.SelectedDate.Value.Date < Ordered.SelectedDate.Value.Date)
            { MessageBox.Show("Укажите обе даты. Доставка не может быть раньше заказа."); return; }
            int code;
            if (!int.TryParse(Code.Text, out code) || code < 100 || code > 999)
            { MessageBox.Show("Код получения должен быть от 100 до 999."); return; }
            var selected = items.FirstOrDefault(i => i.Article == (string)Product.SelectedValue);
            if (Product.SelectedValue != null && (selected == null || selected.Quantity.ToString() != Quantity.Text.Trim()))
            { MessageBox.Show("Сначала нажмите «Добавить» или «Изменить» для выбранного товара."); return; }
            if (items.Count == 0) { MessageBox.Show("Добавьте хотя бы один товар."); return; }

            int number;
            try
            {
                var db = Core.Context.Database;
                using (var transaction = db.BeginTransaction())
                {
                    // Все значения поступают в SQL через параметры EF.
                    if (!orderId.HasValue)
                    {
                        number = db.SqlQuery<int>(@"INSERT INTO dbo.Orders
                            ([Ordered],Delivery,PointId,ClientId,PickupCode,StatusId)
                            OUTPUT INSERTED.Id VALUES (@p0,@p1,@p2,@p3,@p4,@p5)",
                            Ordered.SelectedDate.Value.Date, Delivery.SelectedDate.Value.Date,
                            Point.SelectedValue, Client.SelectedValue, code, Status.SelectedValue).Single();
                    }
                    else
                    {
                        number = orderId.Value;
                        int updated = db.ExecuteSqlCommand(@"UPDATE dbo.Orders SET
                            [Ordered]=@p0, Delivery=@p1, PointId=@p2, ClientId=@p3,
                            PickupCode=@p4, StatusId=@p5 WHERE Id=@p6",
                            Ordered.SelectedDate.Value.Date, Delivery.SelectedDate.Value.Date,
                            Point.SelectedValue, Client.SelectedValue, code, Status.SelectedValue, number);
                        if (updated == 0) throw new InvalidOperationException("Заказ уже удалён.");
                        db.ExecuteSqlCommand("DELETE FROM dbo.OrderItems WHERE OrderId=@p0", number);
                    }
                    foreach (var line in items)
                        db.ExecuteSqlCommand(@"INSERT INTO dbo.OrderItems (OrderId,Article,Quantity)
                            VALUES (@p0,@p1,@p2)", number, line.Article, line.Quantity);
                    transaction.Commit();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось сохранить заказ. " + ex.GetBaseException().Message);
                return;
            }
            SaveButton.IsEnabled = Form.IsEnabled = false;
            MessageBox.Show("Заказ № " + number + " сохранён.");
            Back(sender, e);
        }

        private void Back(object sender, RoutedEventArgs e)
        {
            if (NavigationService.CanGoBack) NavigationService.GoBack();
            else NavigationService.Navigate(new OrdersPage());
        }
    }
}
