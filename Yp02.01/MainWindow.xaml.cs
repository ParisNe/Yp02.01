using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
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

namespace Yp02._01
{
    public partial class MainWindow : Window
    {
        public static int CurrentUserID { get; private set; }
        public static string CurrentRole { get; private set; } = "";

        public MainWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => Login.Focus();
            Closed += (s, e) => Core.Context.Dispose();
        }

        private void SignIn(object sender, RoutedEventArgs e)
        {
            string login = Login.Text.Trim();
            if (login.Length == 0 || Password.Password.Length == 0)
            {
                MessageBox.Show("Введите логин и пароль.");
                return;
            }
            try
            {
                var db = Core.Context;
                var user = (from u in db.Users
                            join r in db.Roles on u.RoleId equals r.Id
                            where u.Login == login
                            select new { u.Id, u.FullName, u.Salt, u.PasswordHash, r.Name }).SingleOrDefault();
                if (user != null)
                {
                    using (var key = new Rfc2898DeriveBytes(Password.Password, user.Salt, 150000, HashAlgorithmName.SHA256))
                    {
                        if (key.GetBytes(32).SequenceEqual(user.PasswordHash))
                        {
                            EnterCatalog(user.Id, user.Name, user.FullName);
                            return;
                        }
                    }
                }
                MessageBox.Show("Неверный логин или пароль!", "Ошибка авторизации", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Проверьте подключение к SaleBicycles в App.config. " + ex.GetBaseException().Message);
            }
            finally { Password.Clear(); }
        }

        private void Guest(object sender, RoutedEventArgs e) => EnterCatalog(0, "Гость", "Гость");

        private void EnterCatalog(int id, string role, string name)
        {
            CurrentUserID = id;
            CurrentRole = role;
            Person.Text = name;
            Password.Clear();
            LoginPanel.Visibility = Visibility.Collapsed;
            SessionPanel.Visibility = Visibility.Visible;
            Screen.Visibility = Visibility.Visible;
            Title = "ВелосипедДрайв • " + role;
            // У каждой сессии своя история переходов.
            var frame = new Frame { NavigationUIVisibility = System.Windows.Navigation.NavigationUIVisibility.Hidden };
            Screen.Content = frame;
            frame.Navigate(new Pages.ProductsPage());
        }

        private void Logout(object sender, RoutedEventArgs e)
        {
            CurrentUserID = 0;
            Person.Text = Login.Text = CurrentRole = "";
            Password.Clear();
            Screen.Content = null;
            Screen.Visibility = SessionPanel.Visibility = Visibility.Collapsed;
            Title = "ВелосипедДрайв • Вход";
            LoginPanel.Visibility = Visibility.Visible;
            Login.Focus();
        }
    }
}
