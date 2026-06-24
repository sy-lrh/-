using System;
using System.Windows;
using Communication.ViewModels;

namespace Communication
{
    public partial class MainWindow : Window
    {
        public MainWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            // App.xaml.cs 统一负责生命周期，在此处无需停止连接管理
        }
    }
}
