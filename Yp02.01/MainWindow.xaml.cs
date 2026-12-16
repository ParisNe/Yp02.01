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
using Yp02._01.Pages;

namespace Yp02._01
{
    /// <summary>
    /// Главное окно приложения магазина игрушек.
    /// </summary>
    public partial class MainWindow : Window
    {
        public static int CurrentUserID = 0;
        public static string CurrentRole = "";

        public MainWindow()
        {
            InitializeComponent();

            MainFrame.Navigate(new LoginPage());
        }

        /// <summary>
        /// Отображает информацию о текущем пользователе.
        /// </summary>
        /// <param name="fullName">ФИО пользователя.</param>
        public void UpdateUser(string fullName)
        {
            UserNameText.Text = fullName;
            UserPanel.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Завершает текущий сеанс пользователя.
        /// </summary>
        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            CurrentUserID = 0;
            CurrentRole = "";

            UserNameText.Text = "";
            UserPanel.Visibility = Visibility.Collapsed;

            MainFrame.Navigate(new LoginPage());
        }
    }
}
