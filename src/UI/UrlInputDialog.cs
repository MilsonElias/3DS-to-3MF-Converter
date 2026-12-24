using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ThreeDsToThreeMf.UI
{
    /// <summary>
    /// Modern dark-studio modal for importing up to 200 direct file URLs.
    /// </summary>
    public class UrlInputDialog : Window
    {
        private TextBox _urlTextBox;
        public List<string> Urls { get; private set; }

        public UrlInputDialog(Window owner, string expectedExt)
        {
            Owner = owner;
            Title = "Importar por URL";
            Width = 540;
            Height = 360;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(11, 15, 25));
            FontFamily = new FontFamily("Segoe UI");
            Resources.MergedDictionaries.Add(ModernTheme.Create());
            Urls = new List<string>();

            Border card = new Border
            {
                Margin = new Thickness(16),
                Background = new SolidColorBrush(Color.FromRgb(18, 24, 38)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(35, 48, 74)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20)
            };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "Importar arquivos " + expectedExt.ToUpperInvariant() + " por URL",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252))
            });
            header.Children.Add(new TextBlock
            {
                Text = "Cole até 200 links diretos abaixo (uma URL por linha):",
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0),
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184))
            });
            Grid.SetRow(header, 0);
            layout.Children.Add(header);

            _urlTextBox = new TextBox
            {
                Style = (Style)Resources["ModernTextBox"],
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 14)
            };
            Grid.SetRow(_urlTextBox, 1);
            layout.Children.Add(_urlTextBox);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button cancelBtn = new Button
            {
                Content = "Cancelar",
                Style = (Style)Resources["GhostButton"],
                Margin = new Thickness(0, 0, 10, 0)
            };
            cancelBtn.Click += delegate { DialogResult = false; Close(); };

            Button addBtn = new Button
            {
                Content = "Adicionar à Fila",
                Style = (Style)Resources["PrimaryButton"]
            };
            addBtn.Click += OnAddClick;

            buttons.Children.Add(cancelBtn);
            buttons.Children.Add(addBtn);
            Grid.SetRow(buttons, 2);
            layout.Children.Add(buttons);

            card.Child = layout;
            Content = card;
        }

        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            string raw = _urlTextBox.Text ?? "";
            string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> parsed = new List<string>();
            for (int i = 0; i < lines.Length && parsed.Count < 200; i++)
            {
                string line = lines[i].Trim();
                Uri uri;
                if (Uri.TryCreate(line, UriKind.Absolute, out uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    parsed.Add(line);
                }
            }

            if (parsed.Count == 0)
            {
                MessageBox.Show(this, "Insira pelo menos uma URL válida (http:// ou https://).",
                    "URL inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Urls = parsed;
            DialogResult = true;
            Close();
        }
    }
}
