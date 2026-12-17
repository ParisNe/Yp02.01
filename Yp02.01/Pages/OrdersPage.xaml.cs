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
using Path = System.IO.Path;

namespace Yp02._01.Pages
{
    /// <summary>Клиенты видят свои заказы, сотрудники — все. Изменения доступны администратору.</summary>
    public partial class OrdersPage : Page
    {
        // Включите для дополнительного раздела «Мои заказы».
        private const bool EnableClientOrders = false;

        internal static bool IsCustomer => EnableClientOrders && MainWindow.CurrentUserID > 0 &&
            (MainWindow.CurrentRole == "Авторизированный клиент" ||
             MainWindow.CurrentRole == "Авторизованный клиент" ||
             MainWindow.CurrentRole == "Клиент");

        private static bool Admin => MainWindow.CurrentUserID > 0 &&
            MainWindow.CurrentRole == "Администратор";
        private static bool Staff => Admin || (MainWindow.CurrentUserID > 0 &&
            MainWindow.CurrentRole == "Менеджер");
        internal static bool CanView => Staff || IsCustomer;

        /// <summary>Очищает персональные данные, когда страница уходит из окна.</summary>
        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            DetailPanel.Visibility = Visibility.Collapsed;
            DetailPanel.DataContext = null;
            OrderList.ItemsSource = null;
            BrowsePanel.Visibility = Visibility.Visible;
            Actions.Visibility = Visibility.Collapsed;
        }

        public OrdersPage() { InitializeComponent(); }

        /// <summary>Связывает заказы с клиентами, пунктами выдачи и составом.</summary>
        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            Actions.Visibility = Admin ? Visibility.Visible : Visibility.Collapsed;
            OrderList.ItemsSource = null;
            ListTitle.Text = Title = IsCustomer ? "Мои заказы" : "Заказы";
            EmptyMessage.Visibility = Visibility.Collapsed;
            if (!CanView)
            {
                EmptyMessage.Text = "Просмотр заказов недоступен.";
                EmptyMessage.Visibility = Visibility.Visible;
                return;
            }
            try
            {
                var db = Core.Context;
                // Ограничиваем запрос до ToList. Однофамильцы могут иметь разные Id.
                int userId = MainWindow.CurrentUserID;
                var allowed = db.Orders.AsQueryable();
                if (!Staff) allowed = allowed.Where(o => o.ClientId == userId);
                var orders = (from o in allowed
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
                if (orders.Count == 0)
                {
                    EmptyMessage.Text = IsCustomer ? "У вас пока нет заказов." : "Заказов пока нет.";
                    EmptyMessage.Visibility = Visibility.Visible;
                    return;
                }
                var lines = (from i in db.OrderItems
                             join o in allowed on i.OrderId equals o.Id
                             orderby i.Article
                             select new { i.OrderId, i.Article, i.Quantity })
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
            if (!CanView) return;
            var row = ((FrameworkElement)sender).DataContext;
            if (row == null) return;
            OrderList.SelectedItem = row;
            if (OrderList.SelectedValue == null) return;
            int id = (int)OrderList.SelectedValue;
            e.Handled = true;
            try
            {
                var db = Core.Context;
                // Ограничиваем запрос до ToList. Однофамильцы могут иметь разные Id.
                int userId = MainWindow.CurrentUserID;
                var allowed = db.Orders.AsQueryable();
                if (!Staff) allowed = allowed.Where(o => o.ClientId == userId);
                var order = (from o in allowed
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
                    MessageBox.Show("Заказ не найден или недоступен.");
                    Page_Loaded(null, null);
                    return;
                }
                var rows = (from item in db.OrderItems
                            join visible in allowed on item.OrderId equals visible.Id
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

        private void DoubleOrder(object sender, RoutedEventArgs e)
        {
            if (Admin) EditOrder(sender, e);
            else ViewOrder(sender, e);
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
