using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>Просмотр заказов сотрудниками и управление заказами администратором.</summary>
    public partial class OrdersPage : Page
    {
        private bool Admin => MainWindow.CurrentRole == "Администратор";

        public OrdersPage() { InitializeComponent(); }

        /// <summary>Связывает заказы с клиентами, пунктами выдачи и составом.</summary>
        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            Actions.Visibility = Admin ? Visibility.Visible : Visibility.Collapsed;
            OrderList.ItemsSource = null;
            if (MainWindow.CurrentRole != "Администратор" && MainWindow.CurrentRole != "Менеджер") return;
            try
            {
                var db = Core.Context;
                var orders = (from o in db.Orders
                              join u in db.Users on o.ClientId equals u.Id
                              join s in db.Statuses on o.StatusId equals s.Id
                              join p in db.Points on o.PointId equals p.Id
                              orderby o.Id descending
                              select new
                              {
                                  o.Id,
                                  o.Ordered,
                                  o.Delivery,
                                  o.PickupCode,
                                  Client = u.FullName,
                                  Status = s.Name,
                                  Address = p.Name
                              }).ToList();
                var lines = db.OrderItems.Select(i => new { i.OrderId, i.Article, i.Quantity })
                    .ToList().ToLookup(i => i.OrderId);
                OrderList.ItemsSource = orders.Select(o => new
                {
                    o.Id,
                    o.Status,
                    o.Address,
                    o.Client,
                    o.Delivery,
                    Items = string.Join("   •   ", lines[o.Id].Select(i => i.Article + " × " + i.Quantity)),
                    Details = "Оформлен — " + (o.Ordered.HasValue ? o.Ordered.Value.ToString("dd.MM.yyyy")
                        : "уточнить дату") + "     Код получения — " + o.PickupCode
                }).ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось загрузить заказы. " + ex.GetBaseException().Message);
            }
        }

        /// <summary>Открывает состав заказа без доступа к полям редактора.</summary>
        private void ViewOrder(object sender, RoutedEventArgs e)
        {
            if (!Admin && MainWindow.CurrentRole != "Менеджер") return;
            var row = ((FrameworkElement)sender).DataContext;
            if (row == null) return;
            OrderList.SelectedItem = row;
            if (OrderList.SelectedValue == null) return;
            int id = (int)OrderList.SelectedValue;
            e.Handled = true;
            try
            {
                var db = Core.Context;
                var order = (from o in db.Orders
                             join u in db.Users on o.ClientId equals u.Id
                             join s in db.Statuses on o.StatusId equals s.Id
                             join p in db.Points on o.PointId equals p.Id
                             where o.Id == id
                             select new
                             {
                                 o.Ordered,
                                 o.Delivery,
                                 o.PickupCode,
                                 Client = u.FullName,
                                 Status = s.Name,
                                 Address = p.Name
                             }).SingleOrDefault();
                if (order == null)
                {
                    MessageBox.Show("Заказ больше не существует.");
                    Page_Loaded(null, null);
                    return;
                }
                var rows = (from item in db.OrderItems
                            join p in db.Products on item.Article equals p.Article
                            where item.OrderId == id
                            orderby p.Article
                            select new { p.Article, p.Title, p.Photo, p.Price, p.Discount, p.Unit, item.Quantity }).ToList();

                // В OrderItems нет исторической цены. Суммы справочные.
                var ru = CultureInfo.GetCultureInfo("ru-RU");
                var positions = rows.Select(r =>
                {
                    decimal price = Math.Round(r.Price * (100 - r.Discount) / 100m, 2, MidpointRounding.AwayFromZero);
                    return new
                    {
                        r.Article,
                        r.Title,
                        r.Quantity,
                        Picture = ProductsPage.LoadPhoto(r.Photo) ?? ProductsPage.LoadPhoto("picture.png"),
                        Calculation = r.Quantity + " " + r.Unit + " × " + price.ToString("N2", ru)
                            + " ₽   •   Скидка " + r.Discount + "%",
                        Amount = price * r.Quantity
                    };
                }).ToList();

                DetailPanel.DataContext = new
                {
                    Heading = "Заказ № " + id + "  •  " + order.Status,
                    Customer = "Клиент — " + order.Client,
                    Pickup = "Пункт выдачи — " + order.Address + "     Код получения — " + order.PickupCode,
                    Dates = "Дата заказа — " + (order.Ordered.HasValue ? order.Ordered.Value.ToString("dd.MM.yyyy") : "уточнить")
                        + "     Доставка — " + order.Delivery.ToString("dd.MM.yyyy"),
                    Positions = positions,
                    Summary = positions.Count == 0 ? "Заказ без позиций" : "Позиций — " + positions.Count
                        + "     По текущим ценам — " + positions.Sum(p => p.Amount).ToString("N2", ru) + " ₽"
                };
                BrowsePanel.Visibility = Visibility.Collapsed;
                DetailPanel.Visibility = Visibility.Visible;
                DetailsScroll.ScrollToTop();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть заказ. " + ex.GetBaseException().Message);
            }
        }

        private void CloseOrder(object sender, RoutedEventArgs e)
        {
            DetailPanel.Visibility = Visibility.Collapsed;
            DetailPanel.DataContext = null;
            BrowsePanel.Visibility = Visibility.Visible;
            OrderList.Focus();
        }

        private void AddOrder(object sender, RoutedEventArgs e)
        {
            if (Admin) NavigationService.Navigate(new EditOrderPage());
        }

        private void EditOrder(object sender, RoutedEventArgs e)
        {
            if (!Admin) return;
            if (OrderList.SelectedValue == null) { MessageBox.Show("Выберите заказ."); return; }
            NavigationService.Navigate(new EditOrderPage((int)OrderList.SelectedValue));
        }

        /// <summary>Связанные позиции удаляются по внешнему ключу ON DELETE CASCADE.</summary>
        private void DeleteOrder(object sender, RoutedEventArgs e)
        {
            if (!Admin) return;
            if (OrderList.SelectedValue == null) { MessageBox.Show("Выберите заказ."); return; }
            int id = (int)OrderList.SelectedValue;
            if (MessageBox.Show("Удалить заказ № " + id + " и все его позиции?", "Удаление заказа",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try
            {
                int count = Core.Context.Database.ExecuteSqlCommand(
                    "DELETE FROM [dbo].[Orders] WHERE [Id]=@p0", id);
                MessageBox.Show(count == 0 ? "Заказ уже удалён." : "Заказ удалён.");
                Page_Loaded(null, null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось удалить заказ. " + ex.GetBaseException().Message);
            }
        }

        private void Back(object sender, RoutedEventArgs e)
        {
            if (NavigationService.CanGoBack) NavigationService.GoBack();
            else NavigationService.Navigate(new ProductsPage());
        }
    }
}
