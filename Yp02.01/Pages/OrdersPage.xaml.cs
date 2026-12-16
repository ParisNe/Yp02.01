using System;
using System.Collections.Generic;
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
