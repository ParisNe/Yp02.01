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

namespace Yp02._01.Pages
{
    /// <summary>
    /// Страница авторизации пользователей.
    /// </summary>
    public partial class LoginPage : Page
    {
        public LoginPage()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Проверяет правильность введенного пароля.
        /// </summary>
        /// <param name="password">Введенный пароль.</param>
        /// <param name="salt">Соль из базы данных.</param>
        /// <param name="passwordHash">Хеш пароля.</param>
        /// <returns>Результат проверки пароля.</returns>
        private bool CheckPassword(string password,
                                   byte[] salt,
                                   byte[] passwordHash)
        {
            using (var hash = new Rfc2898DeriveBytes(
                password,
                salt,
                150000,
                HashAlgorithmName.SHA256))
            {
                return hash.GetBytes(32).SequenceEqual(passwordHash);
            }
        }

        /// <summary>
        /// Выполняет авторизацию пользователя.
        /// </summary>
        private void Login_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string login = LoginTextBox.Text.Trim();
                string password = PasswordTextBox.Password;

                if (string.IsNullOrWhiteSpace(login) ||
                    string.IsNullOrWhiteSpace(password))
                {
                    MessageBox.Show(
                        "Заполните все поля!",
                        "Предупреждение",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                var user = Core.Context.Users
                    .FirstOrDefault(u => u.Login == login);

                if (user == null ||
                    !CheckPassword(password, user.Salt, user.PasswordHash))
                {
                    MessageBox.Show(
                        "Неверный логин или пароль!",
                        "Ошибка авторизации",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    PasswordTextBox.Clear();
                    return;
                }

                var role = Core.Context.Roles
                    .FirstOrDefault(r => r.Id == user.RoleId);

                if (role == null)
                {
                    MessageBox.Show("Роль пользователя не найдена.");
                    return;
                }

                MainWindow.CurrentUserID = user.Id;
                MainWindow.CurrentRole = role.Name;

                MainWindow window =
                    (MainWindow)Application.Current.MainWindow;

                window.UpdateUser(user.FullName);

                NavigationService.Navigate(new ProductsPage());
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ошибка подключения к базе данных:\n" + ex.Message,
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Открывает каталог товаров в режиме гостя.
        /// </summary>
        private void Guest_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.CurrentUserID = 0;
            MainWindow.CurrentRole = "Гость";

            MainWindow window =
                (MainWindow)Application.Current.MainWindow;

            window.UpdateUser("Гость");

            NavigationService.Navigate(new ProductsPage());
        }
    }
}
