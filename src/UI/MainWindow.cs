using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ThreeDsToThreeMf.Models;
using ThreeDsToThreeMf.Services;

namespace ThreeDsToThreeMf.UI
{
    /// <summary>
    /// 3DForge — Ultra-modern dark-studio 3D converter built specifically for 3D printing.
    /// Converts 3DS, OBJ, STL, PLY, and 3MF into print-ready 3MF, Binary STL, or OBJ,
    /// with watertightness check, physical mm dimensions, volume (cm³), and print-bed alignment.
    /// </summary>
    public class MainWindow : Window
    {
        private static readonly Color ColBg = Color.FromRgb(11, 15, 25);
        private static readonly Color ColSurface = Color.FromRgb(18, 24, 38);
        private static readonly Color ColElevated = Color.FromRgb(24, 33, 53);
        private static readonly Color ColBorder = Color.FromRgb(35, 48, 74);
        private static readonly Color ColIndigo = Color.FromRgb(99, 102, 241);
        private static readonly Color ColCyan = Color.FromRgb(6, 182, 212);
        private static readonly Color ColGreen = Color.FromRgb(16, 185, 129);
        private static readonly Color ColAmber = Color.FromRgb(245, 158, 11);
        private static readonly Color ColRed = Color.FromRgb(239, 68, 68);
        private static readonly Color ColTextPrimary = Color.FromRgb(248, 250, 252);
        private static readonly Color ColTextSecondary = Color.FromRgb(148, 163, 184);
        private static readonly Color ColTextMuted = Color.FromRgb(100, 116, 139);

        private OutputFormat _outputFormat = OutputFormat.ThreeMf;
        private int _saveLocationMode = 0; // 0 = Perguntar ao converter, 1 = Pasta escolhida, 2 = Mesma pasta do original
        private string _customOutputFolder = null;
        private string _selectedUnit = "millimeter";

        // Top Bar controls
        private List<Button> _outFormatBtns = new List<Button>();
        private TextBlock _outputFolderText;

        // Save location controls in right panel
        private ComboBox _saveModeCombo;
        private Border _customFolderBox;
        private TextBlock _customFolderPathText;

        // Dropzone controls
        private Border _dropZoneCard;
        private TextBlock _dropTitleText;
        private TextBlock _dropSubText;

        // Queue controls
        private TextBlock _queueHeaderText;
        private StackPanel _queueListPanel;
        private Border _emptyQueueState;
        private Button _convertBtn;
        private Button _exportZipBtn;
        private Button _clearQueueBtn;

        // Right Inspector controls
        private List<Button> _unitChipBtns = new List<Button>();
        private TextBox _scaleTextBox;
        private CheckBox _tglAutoResize;
        private TextBox _targetSizeTextBox;
        private ComboBox _axisCombo;
        private CheckBox _tglCenterBed;
        private CheckBox _tglWeld;
        private CheckBox _tglDegenerate;
        private CheckBox _tglFixNormals;
        private CheckBox _tglMaterials;
        private CheckBox _tglTextures;
        private CheckBox _tglMergeObjects;
        private TextBlock _statsSummaryText;

        private List<JobItem> _jobs = new List<JobItem>();

        private enum JobState
        {
            Pending = 0,
            Running = 1,
            Completed = 2,
            Failed = 3
        }

        private class JobItem
        {
            public string InputPath;
            public string DisplayName;
            public string InputExtLabel;
            public bool IsUrl;
            public OutputFormat OutputFormat;
            public JobState State;
            public ConversionResult Result;

            public Border RowCard;
            public Image ThumbnailImage;
            public TextBlock ThumbPlaceholder;
            public TextBlock FormatPillText;
            public Border StatusBadgeBorder;
            public TextBlock StatusBadgeText;
            public TextBlock PrintDimsText;
            public TextBlock MetaText;
            public ProgressBar Progress;
            public Button SaveBtn;
            public Button FolderBtn;
        }

        public MainWindow()
        {
            Title = "3DForge — Conversor para Impressão 3D";
            Width = 1080;
            Height = 735;
            MinWidth = 900;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(ColBg);
            FontFamily = new FontFamily("Segoe UI");
            TryApplyExecutableIcon();

            Resources.MergedDictionaries.Add(ModernTheme.Create());

            AllowDrop = true;
            DragOver += OnWindowDragOver;
            DragLeave += OnWindowDragLeave;
            Drop += OnWindowDrop;

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            root.Children.Add(BuildTopCommandBar());
            root.Children.Add(BuildMainWorkspace());

            Content = root;
            UpdateOutputFormatUI();
            UpdateUnitChipsUI();
            UpdateSaveLocationUI();
            UpdateQueueSummary();
        }

        private void TryApplyExecutableIcon()
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    using (System.Drawing.Icon ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ico != null)
                        {
                            Icon = Imaging.CreateBitmapSourceFromHIcon(
                                ico.Handle,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                        }
                    }
                }
            }
            catch { }
        }

        private UIElement BuildTopCommandBar()
        {
            Border bar = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 11, 20, 11)
            };
            Grid.SetRow(bar, 0);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Brand
            StackPanel brand = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border logoBox = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = (Brush)Resources["AccentGradient"],
                Margin = new Thickness(0, 0, 11, 0)
            };
            logoBox.Child = new TextBlock
            {
                Text = "◈",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            brand.Children.Add(logoBox);

            StackPanel brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(new TextBlock
            {
                Text = "3DForge",
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ColTextPrimary)
            });
            brandText.Children.Add(new TextBlock
            {
                Text = "Conversor para Impressão 3D",
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted),
                Margin = new Thickness(0, -1, 0, 0)
            });
            brand.Children.Add(brandText);
            Grid.SetColumn(brand, 0);
            g.Children.Add(brand);

            // Center: Target 3D Printer Output Format Switcher (3MF | STL | OBJ)
            StackPanel centerWrap = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            centerWrap.Children.Add(new TextBlock
            {
                Text = "SAÍDA:",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            Border segContainer = new Border
            {
                Background = new SolidColorBrush(ColBg),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3)
            };

            StackPanel segStack = new StackPanel { Orientation = Orientation.Horizontal };
            segStack.Children.Add(CreateOutputFormatButton("3MF  (Recomendado)", OutputFormat.ThreeMf));
            segStack.Children.Add(CreateOutputFormatButton("STL  (Universal)", OutputFormat.Stl));
            segStack.Children.Add(CreateOutputFormatButton("OBJ", OutputFormat.Obj));
            segContainer.Child = segStack;
            centerWrap.Children.Add(segContainer);

            Grid.SetColumn(centerWrap, 1);
            g.Children.Add(centerWrap);

            // Right: Output Folder Pill
            StackPanel rightControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            Button folderPill = new Button
            {
                Style = (Style)Resources["GhostButton"],
                Padding = new Thickness(12, 6, 12, 6),
                ToolTip = "Escolher pasta padrão onde os arquivos prontos serão salvos"
            };
            StackPanel fpInner = new StackPanel { Orientation = Orientation.Horizontal };
            fpInner.Children.Add(new TextBlock { Text = "📁", Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            _outputFolderText = new TextBlock
            {
                Text = "Perguntar ao converter",
                MaxWidth = 175,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            fpInner.Children.Add(_outputFolderText);
            folderPill.Content = fpInner;
            folderPill.Click += OnChooseOutputFolder;
            rightControls.Children.Add(folderPill);

            Grid.SetColumn(rightControls, 2);
            g.Children.Add(rightControls);

            bar.Child = g;
            return bar;
        }

        private Button CreateOutputFormatButton(string label, OutputFormat fmt)
        {
            Button btn = new Button
            {
                Content = label,
                Tag = fmt,
                Padding = new Thickness(14, 6, 14, 6),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;

            OutputFormat targetFmt = fmt;
            btn.Click += delegate
            {
                _outputFormat = targetFmt;
                UpdateOutputFormatUI();
            };

            _outFormatBtns.Add(btn);
            return btn;
        }

        private UIElement BuildMainWorkspace()
        {
            Grid workspace = new Grid { Margin = new Thickness(20) };
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(318) });
            Grid.SetRow(workspace, 1);

            // LEFT PANE: Dropzone + Live Queue
            Grid leftPane = new Grid();
            leftPane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            leftPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            leftPane.Children.Add(BuildDropzoneCard());
            leftPane.Children.Add(BuildQueuePanel());

            Grid.SetColumn(leftPane, 0);
            workspace.Children.Add(leftPane);

            // RIGHT PANE: 3D Printing Preparation Inspector
            UIElement inspector = BuildSettingsInspector();
            Grid.SetColumn(inspector, 2);
            workspace.Children.Add(inspector);

            return workspace;
        }

        private UIElement BuildDropzoneCard()
        {
            Border card = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                BorderBrush = new SolidColorBrush(Color.FromRgb(46, 65, 102)),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(22, 20, 22, 20)
            };
            _dropZoneCard = card;
            Grid.SetRow(card, 0);

            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            // Accepted input format pills row
            StackPanel pills = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            };
            string[] fmts = new string[] { "3DS", "OBJ", "STL", "PLY", "3MF" };
            for (int i = 0; i < fmts.Length; i++)
            {
                Border pill = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(23, 33, 54)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(43, 59, 92)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(3, 0, 3, 0)
                };
                pill.Child = new TextBlock
                {
                    Text = fmts[i],
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(ColTextSecondary)
                };
                pills.Children.Add(pill);
            }
            sp.Children.Add(pills);

            _dropTitleText = new TextBlock
            {
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            sp.Children.Add(_dropTitleText);

            _dropSubText = new TextBlock
            {
                FontSize = 12.5,
                Foreground = new SolidColorBrush(ColTextSecondary),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 16)
            };
            sp.Children.Add(_dropSubText);

            // Buttons row
            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Button addFilesBtn = new Button
            {
                Content = "+  Selecionar Modelos 3D",
                Style = (Style)Resources["PrimaryButton"],
                Margin = new Thickness(0, 0, 10, 0)
            };
            addFilesBtn.Click += OnBrowseFilesClick;
            btnRow.Children.Add(addFilesBtn);

            Button addFolderBtn = new Button
            {
                Content = "📂  Pasta",
                Style = (Style)Resources["GhostButton"],
                Margin = new Thickness(0, 0, 10, 0),
                ToolTip = "Converter todos os arquivos 3D de uma pasta"
            };
            addFolderBtn.Click += OnBrowseFolderClick;
            btnRow.Children.Add(addFolderBtn);

            Button addUrlBtn = new Button
            {
                Content = "🔗  URL",
                Style = (Style)Resources["GhostButton"],
                ToolTip = "Baixar e converter até 200 URLs"
            };
            addUrlBtn.Click += OnAddUrlsClick;
            btnRow.Children.Add(addUrlBtn);

            sp.Children.Add(btnRow);
            card.Child = sp;
            return card;
        }

        private UIElement BuildQueuePanel()
        {
            Border card = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14)
            };
            Grid.SetRow(card, 2);

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border hdr = new Border
            {
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 11, 16, 11)
            };
            DockPanel dp = new DockPanel();

            _queueHeaderText = new TextBlock
            {
                Text = "Fila de Conversão",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_queueHeaderText, Dock.Left);
            dp.Children.Add(_queueHeaderText);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            _exportZipBtn = new Button
            {
                Content = "📦 Exportar .ZIP",
                Style = (Style)Resources["RowActionButton"],
                Margin = new Thickness(0, 0, 6, 0)
            };
            _exportZipBtn.Click += OnDownloadAllZipClick;
            actions.Children.Add(_exportZipBtn);

            _clearQueueBtn = new Button
            {
                Content = "Limpar",
                Style = (Style)Resources["RowActionButton"]
            };
            _clearQueueBtn.Click += delegate
            {
                _jobs.Clear();
                _queueListPanel.Children.Clear();
                UpdateQueueSummary();
            };
            actions.Children.Add(_clearQueueBtn);

            dp.Children.Add(actions);
            hdr.Child = dp;
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            Grid listHost = new Grid();
            Grid.SetRow(listHost, 1);

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(14, 12, 14, 12)
            };
            _queueListPanel = new StackPanel();
            sv.Content = _queueListPanel;
            listHost.Children.Add(sv);

            _emptyQueueState = new Border { IsHitTestVisible = false };
            StackPanel emptyStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            emptyStack.Children.Add(new TextBlock
            {
                Text = "Adicione modelos 3D na fila",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextMuted),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            emptyStack.Children.Add(new TextBlock
            {
                Text = "Ajuste o formato de saída e as opções ao lado, depois clique em Converter.",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(74, 88, 112)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            });
            _emptyQueueState.Child = emptyStack;
            listHost.Children.Add(_emptyQueueState);

            g.Children.Add(listHost);

            // Bottom Action Bar with prominent "Converter" button
            Border bottomBar = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(14, 19, 31)),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 14, 14),
                Padding = new Thickness(16, 11, 16, 11)
            };
            DockPanel bottomDock = new DockPanel();

            _convertBtn = new Button
            {
                Content = "▶  Converter",
                Style = (Style)Resources["PrimaryButton"],
                Padding = new Thickness(24, 9, 24, 9),
                FontSize = 13.5,
                IsEnabled = false
            };
            _convertBtn.Click += OnConvertButtonClick;
            DockPanel.SetDock(_convertBtn, Dock.Right);
            bottomDock.Children.Add(_convertBtn);

            TextBlock hint = new TextBlock
            {
                Text = "Revise as opções à direita antes de converter",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            bottomDock.Children.Add(hint);

            bottomBar.Child = bottomDock;
            Grid.SetRow(bottomBar, 2);
            g.Children.Add(bottomBar);

            card.Child = g;
            return card;
        }

        private UIElement BuildSettingsInspector()
        {
            Border card = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14)
            };

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border hdr = new Border
            {
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 12, 16, 12)
            };
            hdr.Child = new TextBlock
            {
                Text = "Preparação p/ Impressão 3D",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary)
            };
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(16, 13, 16, 13)
            };
            Grid.SetRow(sv, 1);

            StackPanel sp = new StackPanel();

            // Save location selector (clear, prominent, right at the top!)
            sp.Children.Add(CreateSectionLabel("LOCAL PARA SALVAR"));
            _saveModeCombo = new ComboBox
            {
                Style = (Style)Resources["ModernComboBox"],
                Margin = new Thickness(0, 6, 0, 8)
            };
            _saveModeCombo.Items.Add("Perguntar onde salvar ao converter");
            _saveModeCombo.Items.Add("Salvar em pasta escolhida");
            _saveModeCombo.Items.Add("Mesma pasta do arquivo original");
            _saveModeCombo.SelectedIndex = 0;
            _saveModeCombo.SelectionChanged += delegate
            {
                _saveLocationMode = Math.Max(0, _saveModeCombo.SelectedIndex);
                UpdateSaveLocationUI();
            };
            sp.Children.Add(_saveModeCombo);

            _customFolderBox = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(14, 20, 34)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(39, 53, 82)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(9, 6, 6, 6),
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel folderDock = new DockPanel();
            Button pickDirBtn = new Button
            {
                Content = "📂 Escolher",
                Style = (Style)Resources["RowActionButton"],
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(8, 0, 0, 0)
            };
            pickDirBtn.Click += OnChooseOutputFolder;
            DockPanel.SetDock(pickDirBtn, Dock.Right);
            folderDock.Children.Add(pickDirBtn);

            _customFolderPathText = new TextBlock
            {
                Text = "Nenhuma pasta selecionada",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextSecondary),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            folderDock.Children.Add(_customFolderPathText);
            _customFolderBox.Child = folderDock;
            sp.Children.Add(_customFolderBox);

            sp.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(ColBorder),
                Margin = new Thickness(0, 0, 0, 12)
            });

            // Unit selector
            sp.Children.Add(CreateSectionLabel("UNIDADE DO FATIADOR (3MF)"));
            Grid unitGrid = new Grid { Margin = new Thickness(0, 6, 0, 13) };
            string[,] units = new string[,] { { "mm", "millimeter" }, { "cm", "centimeter" }, { "m", "meter" }, { "in", "inch" } };
            for (int i = 0; i < 4; i++)
            {
                unitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                string label = units[i, 0];
                string val = units[i, 1];
                Button chip = new Button
                {
                    Content = label,
                    Tag = val,
                    Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 3 ? 0 : 4, 0),
                    Padding = new Thickness(0, 6, 0, 6),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand
                };
                ControlTemplate chipTpl = new ControlTemplate(typeof(Button));
                FrameworkElementFactory cbd = new FrameworkElementFactory(typeof(Border));
                cbd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
                cbd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                cbd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                cbd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
                cbd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                FrameworkElementFactory ccp = new FrameworkElementFactory(typeof(ContentPresenter));
                ccp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                ccp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                cbd.AppendChild(ccp);
                chipTpl.VisualTree = cbd;
                chip.Template = chipTpl;

                string capturedVal = val;
                chip.Click += delegate
                {
                    _selectedUnit = capturedVal;
                    UpdateUnitChipsUI();
                };

                _unitChipBtns.Add(chip);
                Grid.SetColumn(chip, i);
                unitGrid.Children.Add(chip);
            }
            sp.Children.Add(unitGrid);

            // Scale + 3D Printing unit conversion presets
            sp.Children.Add(CreateSectionLabel("ESCALA MANUAL (CONVERSÃO DE UNIDADES)"));
            DockPanel scaleRow = new DockPanel { Margin = new Thickness(0, 6, 0, 12) };

            StackPanel presets = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(presets, Dock.Right);
            string[,] presetVals = new string[,]
            {
                { "1×", "1.0", "Sem escala" },
                { "10×", "10", "Centímetros → Milímetros" },
                { "25.4×", "25.4", "Polegadas → Milímetros" },
                { "1000×", "1000", "Metros → Milímetros" }
            };
            for (int i = 0; i < presetVals.GetLength(0); i++)
            {
                string lbl = presetVals[i, 0];
                string val = presetVals[i, 1];
                string tip = presetVals[i, 2];
                Button pb = new Button
                {
                    Content = lbl,
                    ToolTip = tip,
                    Style = (Style)Resources["RowActionButton"],
                    Margin = new Thickness(4, 0, 0, 0),
                    Padding = new Thickness(7, 6, 7, 6)
                };
                pb.Click += delegate
                {
                    _scaleTextBox.Text = val;
                    _tglAutoResize.IsChecked = false;
                };
                presets.Children.Add(pb);
            }
            scaleRow.Children.Add(presets);

            _scaleTextBox = new TextBox
            {
                Text = "1.0",
                Style = (Style)Resources["ModernTextBox"]
            };
            scaleRow.Children.Add(_scaleTextBox);
            sp.Children.Add(scaleRow);

            // Auto-Resize to target mm (great for 3DS/OBJ with unknown scale!)
            _tglAutoResize = CreateToggle("Ajustar maior lado (mm):", false);
            sp.Children.Add(_tglAutoResize);

            DockPanel targetRow = new DockPanel { Margin = new Thickness(0, 2, 0, 12) };
            TextBlock mmLbl = new TextBlock
            {
                Text = "mm",
                Foreground = new SolidColorBrush(ColTextMuted),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            DockPanel.SetDock(mmLbl, Dock.Right);
            targetRow.Children.Add(mmLbl);

            _targetSizeTextBox = new TextBox
            {
                Text = "100",
                Style = (Style)Resources["ModernTextBox"],
                IsEnabled = false
            };
            targetRow.Children.Add(_targetSizeTextBox);
            _tglAutoResize.Checked += delegate { _targetSizeTextBox.IsEnabled = true; };
            _tglAutoResize.Unchecked += delegate { _targetSizeTextBox.IsEnabled = false; };
            sp.Children.Add(targetRow);

            // Axis orientation
            sp.Children.Add(CreateSectionLabel("ORIENTAÇÃO NA MESA"));
            _axisCombo = new ComboBox
            {
                Style = (Style)Resources["ModernComboBox"],
                Margin = new Thickness(0, 6, 0, 14)
            };
            _axisCombo.Items.Add("Manter orientação original");
            _axisCombo.Items.Add("Y-Up → Z-Up (deitar p/ impressão)");
            _axisCombo.Items.Add("Z-Up → Y-Up (-90° eixo X)");
            _axisCombo.SelectedIndex = 0;
            sp.Children.Add(_axisCombo);

            // Divider
            sp.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(ColBorder),
                Margin = new Thickness(0, 0, 0, 11)
            });

            // Slicer optimization toggles
            sp.Children.Add(CreateSectionLabel("REPARO & OTIMIZAÇÃO P/ IMPRESSORA"));
            sp.Children.Add(new Border { Height = 3 });

            _tglCenterBed = CreateToggle("Apoiar na mesa de impressão (Z = 0)", true);
            _tglWeld = CreateToggle("Soldar vértices duplicados", true);
            _tglDegenerate = CreateToggle("Remover faces degeneradas", true);
            _tglFixNormals = CreateToggle("Corrigir normais e volume", true);
            _tglMaterials = CreateToggle("Preservar cores e materiais (3MF)", true);
            _tglTextures = CreateToggle("Embutir texturas (TGA/BMP → PNG)", true);
            _tglMergeObjects = CreateToggle("Unir múltiplas partes em 1 peça", false);

            sp.Children.Add(_tglCenterBed);
            sp.Children.Add(_tglWeld);
            sp.Children.Add(_tglDegenerate);
            sp.Children.Add(_tglFixNormals);
            sp.Children.Add(_tglMaterials);
            sp.Children.Add(_tglTextures);
            sp.Children.Add(_tglMergeObjects);

            sv.Content = sp;
            g.Children.Add(sv);

            Border foot = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(14, 19, 31)),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 14, 14),
                Padding = new Thickness(16, 10, 16, 10)
            };
            _statsSummaryText = new TextBlock
            {
                Text = "Compatível com Bambu, Prusa, Orca e Cura",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted)
            };
            foot.Child = _statsSummaryText;
            Grid.SetRow(foot, 2);
            g.Children.Add(foot);

            card.Child = g;
            return card;
        }

        private TextBlock CreateSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ColTextMuted)
            };
        }

        private CheckBox CreateToggle(string label, bool isChecked)
        {
            return new CheckBox
            {
                Content = label,
                IsChecked = isChecked,
                Style = (Style)Resources["ModernToggle"]
            };
        }

        private void UpdateOutputFormatUI()
        {
            for (int i = 0; i < _outFormatBtns.Count; i++)
            {
                Button b = _outFormatBtns[i];
                bool active = ((OutputFormat)b.Tag == _outputFormat);
                b.Background = active ? (Brush)Resources["AccentGradient"] : Brushes.Transparent;
                b.Foreground = active ? Brushes.White : new SolidColorBrush(ColTextSecondary);
            }

            string targetName = ConversionService.GetExtensionForOutput(_outputFormat).TrimStart('.').ToUpperInvariant();
            _dropTitleText.Text = "Arraste modelos 3D para converter em ." + targetName;
            _dropSubText.Text = (_outputFormat == OutputFormat.ThreeMf)
                ? "Pronto para Bambu Studio, PrusaSlicer, OrcaSlicer e Cura • Reparo automático de malha"
                : (_outputFormat == OutputFormat.Stl)
                    ? "STL Binário universal para qualquer impressora FDM ou Resina (Chitubox / Lychee)"
                    : "Exporta malha otimizada e alinhada na mesa no formato Wavefront OBJ";

            // Update format badge on all pending (not yet converted) items
            for (int i = 0; i < _jobs.Count; i++)
            {
                if (_jobs[i].State == JobState.Pending)
                {
                    _jobs[i].OutputFormat = _outputFormat;
                    _jobs[i].FormatPillText.Text = _jobs[i].InputExtLabel + " → " + targetName;
                }
            }
        }

        private void UpdateUnitChipsUI()
        {
            for (int i = 0; i < _unitChipBtns.Count; i++)
            {
                Button b = _unitChipBtns[i];
                bool active = string.Equals((string)b.Tag, _selectedUnit, StringComparison.OrdinalIgnoreCase);
                b.Background = new SolidColorBrush(active ? Color.FromArgb(45, 99, 102, 241) : Color.FromRgb(14, 20, 34));
                b.BorderBrush = new SolidColorBrush(active ? ColIndigo : Color.FromRgb(39, 53, 82));
                b.Foreground = new SolidColorBrush(active ? ColTextPrimary : ColTextSecondary);
            }
        }

        private ConversionOptions ReadCurrentOptions()
        {
            ConversionOptions opt = new ConversionOptions();
            opt.Unit = _selectedUnit;

            double scale = 1.0;
            string sTxt = (_scaleTextBox.Text ?? "1.0").Trim().Replace(',', '.');
            if (double.TryParse(sTxt, NumberStyles.Float, CultureInfo.InvariantCulture, out scale) && scale > 0)
                opt.ScaleFactor = scale;

            opt.AutoResizeToTargetMm = _tglAutoResize.IsChecked == true;
            double targetMm = 100.0;
            string tTxt = (_targetSizeTextBox.Text ?? "100").Trim().Replace(',', '.');
            if (double.TryParse(tTxt, NumberStyles.Float, CultureInfo.InvariantCulture, out targetMm) && targetMm > 0.1)
                opt.TargetMaxSizeMm = targetMm;

            opt.AxisMode = (AxisMode)Math.Max(0, _axisCombo.SelectedIndex);
            opt.CenterOnPrintBed = _tglCenterBed.IsChecked == true;
            opt.WeldDuplicateVertices = _tglWeld.IsChecked == true;
            opt.RemoveDegenerateFaces = _tglDegenerate.IsChecked == true;
            opt.FixWindingAndNormals = _tglFixNormals.IsChecked == true;
            opt.IncludeMaterialsAndColors = _tglMaterials.IsChecked == true;
            opt.IncludeTextures = _tglTextures.IsChecked == true;
            opt.MergeObjects = _tglMergeObjects.IsChecked == true;
            return opt;
        }

        private void UpdateSaveLocationUI()
        {
            if (_saveModeCombo != null && _saveModeCombo.SelectedIndex != _saveLocationMode)
                _saveModeCombo.SelectedIndex = _saveLocationMode;

            if (_customFolderBox != null)
                _customFolderBox.Visibility = (_saveLocationMode == 1) ? Visibility.Visible : Visibility.Collapsed;

            if (_saveLocationMode == 0)
            {
                _outputFolderText.Text = "Perguntar ao converter";
                _outputFolderText.ToolTip = "Abre a janela para escolher o local de salvamento ao clicar em Converter";
            }
            else if (_saveLocationMode == 1)
            {
                if (!string.IsNullOrEmpty(_customOutputFolder))
                {
                    string shortName = Path.GetFileName(_customOutputFolder);
                    _outputFolderText.Text = string.IsNullOrEmpty(shortName) ? _customOutputFolder : shortName;
                    _outputFolderText.ToolTip = _customOutputFolder;
                    if (_customFolderPathText != null)
                    {
                        _customFolderPathText.Text = _customOutputFolder;
                        _customFolderPathText.ToolTip = _customOutputFolder;
                    }
                }
                else
                {
                    _outputFolderText.Text = "Escolher pasta...";
                    if (_customFolderPathText != null)
                        _customFolderPathText.Text = "Clique em Escolher...";
                }
            }
            else
            {
                _outputFolderText.Text = "Pasta de origem";
                _outputFolderText.ToolTip = "Salva na mesma pasta do arquivo original";
            }
        }

        private void OnChooseOutputFolder(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Escolha a pasta onde os arquivos convertidos serão salvos:";
                if (!string.IsNullOrEmpty(_customOutputFolder) && Directory.Exists(_customOutputFolder))
                    dlg.SelectedPath = _customOutputFolder;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _customOutputFolder = dlg.SelectedPath;
                    _saveLocationMode = 1;
                    UpdateSaveLocationUI();
                }
            }
        }

        private void OnBrowseFilesClick(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Multiselect = true,
                Title = "Selecionar modelos 3D para impressão",
                Filter = "Modelos 3D (*.3ds;*.obj;*.stl;*.ply;*.3mf)|*.3ds;*.obj;*.stl;*.ply;*.3mf|3D Studio (*.3ds)|*.3ds|Wavefront OBJ (*.obj)|*.obj|STL (*.stl)|*.stl|PLY (*.ply)|*.ply|3MF (*.3mf)|*.3mf|Todos (*.*)|*.*"
            };

            if (dlg.ShowDialog(this) == true && dlg.FileNames.Length > 0)
                EnqueueFiles(dlg.FileNames);
        }

        private void OnBrowseFolderClick(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Selecione uma pasta contendo arquivos 3D (3DS, OBJ, STL, PLY, 3MF):";
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    List<string> found = CollectSupportedFilesFromDir(dlg.SelectedPath);
                    if (found.Count == 0)
                    {
                        MessageBox.Show(this, "Nenhum arquivo 3D suportado encontrado nesta pasta.",
                            "Pasta vazia", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    EnqueueFiles(found.ToArray());
                }
            }
        }

        private void OnAddUrlsClick(object sender, RoutedEventArgs e)
        {
            UrlInputDialog dlg = new UrlInputDialog(this, "3DS / OBJ / STL / PLY / 3MF");
            if (dlg.ShowDialog() == true && dlg.Urls.Count > 0)
                EnqueueUrls(dlg.Urls);
        }

        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                _dropZoneCard.BorderBrush = new SolidColorBrush(ColCyan);
                _dropZoneCard.Background = new SolidColorBrush(Color.FromRgb(21, 31, 50));
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnWindowDragLeave(object sender, DragEventArgs e)
        {
            ResetDropzoneHighlight();
        }

        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            ResetDropzoneHighlight();
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

            string[] dropped = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (dropped == null || dropped.Length == 0) return;

            List<string> files = new List<string>();
            for (int i = 0; i < dropped.Length; i++)
            {
                string p = dropped[i];
                if (Directory.Exists(p))
                    files.AddRange(CollectSupportedFilesFromDir(p));
                else if (File.Exists(p))
                    files.Add(p);
            }

            if (files.Count > 0)
                EnqueueFiles(files.ToArray());
        }

        private static List<string> CollectSupportedFilesFromDir(string dir)
        {
            List<string> list = new List<string>();
            string[] all = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);
            for (int i = 0; i < all.Length; i++)
                if (ConversionService.IsSupportedInput(all[i]))
                    list.Add(all[i]);
            return list;
        }

        private void ResetDropzoneHighlight()
        {
            _dropZoneCard.BorderBrush = new SolidColorBrush(Color.FromRgb(46, 65, 102));
            _dropZoneCard.Background = new SolidColorBrush(ColSurface);
        }

        public void EnqueueFiles(string[] filePaths)
        {
            OutputFormat fmt = _outputFormat;

            for (int i = 0; i < filePaths.Length; i++)
            {
                string path = filePaths[i];
                string inExt = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
                if (string.IsNullOrEmpty(inExt)) inExt = "3D";
                long size = File.Exists(path) ? new FileInfo(path).Length : 0;
                JobItem job = CreateJobRow(path, Path.GetFileName(path), inExt, fmt, false, size);
                _jobs.Add(job);
                _queueListPanel.Children.Insert(0, job.RowCard);
            }

            UpdateQueueSummary();
        }

        private void EnqueueUrls(List<string> urls)
        {
            OutputFormat fmt = _outputFormat;

            for (int i = 0; i < urls.Count; i++)
            {
                string url = urls[i];
                string display = url.Length > 52 ? (url.Substring(0, 49) + "...") : url;
                JobItem job = CreateJobRow(url, display, "URL", fmt, true, 0);
                _jobs.Add(job);
                _queueListPanel.Children.Insert(0, job.RowCard);
            }

            UpdateQueueSummary();
        }

        private void OnConvertButtonClick(object sender, RoutedEventArgs e)
        {
            if (_jobs.Count == 0) return;

            // Collect jobs to convert (pending items first; if none pending, reconvert all non-running items)
            bool hasPending = false;
            for (int i = 0; i < _jobs.Count; i++)
                if (_jobs[i].State == JobState.Pending) { hasPending = true; break; }

            List<JobItem> targets = new List<JobItem>();
            for (int i = 0; i < _jobs.Count; i++)
            {
                JobItem j = _jobs[i];
                if (j.State == JobState.Running) continue;
                if (hasPending && j.State != JobState.Pending) continue;
                targets.Add(j);
            }
            if (targets.Count == 0) return;

            OutputFormat fmt = _outputFormat;
            string outExt = ConversionService.GetExtensionForOutput(fmt);
            string outDir = null;
            string singleExplicitPath = null;

            if (_saveLocationMode == 0)
            {
                // Ask user where to save right now!
                if (targets.Count == 1)
                {
                    JobItem single = targets[0];
                    string defaultName = Path.GetFileNameWithoutExtension(single.DisplayName) + outExt;
                    string filter = (fmt == OutputFormat.ThreeMf) ? "Arquivo 3MF (*.3mf)|*.3mf"
                                  : (fmt == OutputFormat.Stl) ? "Arquivo STL Binário (*.stl)|*.stl"
                                  : "Arquivo Wavefront OBJ (*.obj)|*.obj";
                    SaveFileDialog sfd = new SaveFileDialog
                    {
                        Title = "Escolher local e nome do arquivo convertido",
                        FileName = defaultName,
                        Filter = filter
                    };
                    if (!single.IsUrl && File.Exists(single.InputPath))
                        sfd.InitialDirectory = Path.GetDirectoryName(single.InputPath);
                    else if (!string.IsNullOrEmpty(_customOutputFolder) && Directory.Exists(_customOutputFolder))
                        sfd.InitialDirectory = _customOutputFolder;

                    if (sfd.ShowDialog(this) != true)
                        return; // user cancelled

                    singleExplicitPath = sfd.FileName;
                    _customOutputFolder = Path.GetDirectoryName(singleExplicitPath);
                }
                else
                {
                    using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.Description = string.Format("Escolha a pasta onde os {0} arquivos convertidos serão salvos:", targets.Count);
                        if (!string.IsNullOrEmpty(_customOutputFolder) && Directory.Exists(_customOutputFolder))
                            fbd.SelectedPath = _customOutputFolder;

                        if (fbd.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                            return;

                        outDir = fbd.SelectedPath;
                        _customOutputFolder = outDir;
                    }
                }
            }
            else if (_saveLocationMode == 1)
            {
                if (string.IsNullOrEmpty(_customOutputFolder))
                {
                    using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.Description = "Escolha a pasta de saída para salvar os arquivos:";
                        if (fbd.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                            return;
                        _customOutputFolder = fbd.SelectedPath;
                        UpdateSaveLocationUI();
                    }
                }
                outDir = _customOutputFolder;
            }
            else
            {
                // Mode 2: same folder as source file
                outDir = null;
            }

            ConversionOptions options = ReadCurrentOptions();
            string outTag = outExt.TrimStart('.').ToUpperInvariant();

            for (int i = 0; i < targets.Count; i++)
            {
                JobItem job = targets[i];
                job.State = JobState.Running;
                job.OutputFormat = fmt;
                job.Result = null;
                job.FormatPillText.Text = job.InputExtLabel + " → " + outTag;
                job.Progress.Visibility = Visibility.Visible;
                job.Progress.IsIndeterminate = true;
                job.Progress.Foreground = new SolidColorBrush(ColIndigo);
                job.StatusBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(38, 6, 182, 212));
                job.StatusBadgeText.Foreground = new SolidColorBrush(ColCyan);
                job.StatusBadgeText.Text = job.IsUrl ? "Baixando..." : "Convertendo...";
                job.PrintDimsText.Text = "Analisando malha, reparando normais e gerando prévia 3D...";
                job.MetaText.Text = "";
                job.SaveBtn.IsEnabled = false;
                job.FolderBtn.IsEnabled = false;

                if (job.IsUrl)
                {
                    string targetOut = string.IsNullOrEmpty(outDir)
                        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "3DForge_Impressao3D")
                        : outDir;
                    RunUrlConversionAsync(job, job.InputPath, targetOut, singleExplicitPath, fmt, options.Clone());
                }
                else
                {
                    RunConversionAsync(job, job.InputPath, outDir, singleExplicitPath, fmt, options.Clone());
                }
            }
            UpdateQueueSummary();
        }

        private JobItem CreateJobRow(string inputPath, string displayName, string inExt, OutputFormat fmt, bool isUrl, long initialBytes)
        {
            string outExt = ConversionService.GetExtensionForOutput(fmt).TrimStart('.').ToUpperInvariant();
            JobItem job = new JobItem
            {
                InputPath = inputPath,
                DisplayName = displayName,
                InputExtLabel = inExt,
                IsUrl = isUrl,
                OutputFormat = fmt,
                State = JobState.Pending
            };

            Border row = new Border
            {
                Background = new SolidColorBrush(ColElevated),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 8)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 52x52 3D Thumbnail
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 52x52 Rounded Thumbnail Preview Box
            Border thumbFrame = new Border
            {
                Width = 52,
                Height = 52,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromRgb(14, 20, 34)),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid thumbGrid = new Grid();
            TextBlock thumbPlaceholder = new TextBlock
            {
                Text = "3D",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ColTextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Image thumbImg = new Image
            {
                Stretch = Stretch.Uniform,
                Margin = new Thickness(3)
            };
            RenderOptions.SetBitmapScalingMode(thumbImg, BitmapScalingMode.HighQuality);
            thumbGrid.Children.Add(thumbPlaceholder);
            thumbGrid.Children.Add(thumbImg);
            thumbFrame.Child = thumbGrid;
            Grid.SetColumn(thumbFrame, 0);
            g.Children.Add(thumbFrame);

            StackPanel left = new StackPanel();
            StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal };

            // Input -> Output badge
            Border fmtBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(38, 99, 102, 241)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock fmtTxt = new TextBlock
            {
                Text = inExt + " → " + outExt,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(165, 180, 252))
            };
            fmtBadge.Child = fmtTxt;
            titleLine.Children.Add(fmtBadge);

            titleLine.Children.Add(new TextBlock
            {
                Text = displayName,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 260
            });

            // Status Pill (Pending initially)
            Border statusBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(40, 148, 163, 184)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock statusTxt = new TextBlock
            {
                Text = "Na fila",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(ColTextSecondary)
            };
            statusBadge.Child = statusTxt;
            titleLine.Children.Add(statusBadge);
            left.Children.Add(titleLine);

            // Physical print dimensions / queued info line
            TextBlock dimsTxt = new TextBlock
            {
                Text = isUrl
                    ? "URL adicionada — clique em \"Converter\" para baixar e processar"
                    : string.Format("Tamanho: {0}  •  Aguardando clique em \"Converter\"", ConversionService.FormatBytes(initialBytes)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextSecondary),
                Margin = new Thickness(0, 5, 12, 1),
                TextWrapping = TextWrapping.Wrap
            };
            left.Children.Add(dimsTxt);

            // Secondary technical stats
            TextBlock metaTxt = new TextBlock
            {
                Text = isUrl ? inputPath : inputPath,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                Margin = new Thickness(0, 0, 12, 5),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            left.Children.Add(metaTxt);

            ProgressBar pb = new ProgressBar
            {
                Height = 3.5,
                IsIndeterminate = false,
                Value = 0,
                Visibility = Visibility.Collapsed,
                Foreground = new SolidColorBrush(ColIndigo),
                Background = new SolidColorBrush(Color.FromRgb(28, 39, 64)),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 1, 14, 0)
            };
            left.Children.Add(pb);

            Grid.SetColumn(left, 1);
            g.Children.Add(left);

            // Action Buttons
            StackPanel btns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Button saveBtn = new Button
            {
                Content = "Salvar",
                Style = (Style)Resources["RowActionButton"],
                IsEnabled = false,
                Margin = new Thickness(0, 0, 5, 0)
            };
            saveBtn.Click += delegate { SaveJobCopyAs(job); };

            Button folderBtn = new Button
            {
                Content = "📂",
                Style = (Style)Resources["RowActionButton"],
                IsEnabled = false,
                ToolTip = "Abrir pasta do arquivo convertido",
                Margin = new Thickness(0, 0, 5, 0)
            };
            folderBtn.Click += delegate
            {
                if (job.Result != null && !string.IsNullOrEmpty(job.Result.OutputPath) && File.Exists(job.Result.OutputPath))
                    Process.Start("explorer.exe", "/select,\"" + job.Result.OutputPath + "\"");
            };

            Button delBtn = new Button
            {
                Content = "✕",
                Style = (Style)Resources["RowActionButton"],
                ToolTip = "Remover item"
            };
            delBtn.Click += delegate
            {
                _jobs.Remove(job);
                _queueListPanel.Children.Remove(row);
                UpdateQueueSummary();
            };

            btns.Children.Add(saveBtn);
            btns.Children.Add(folderBtn);
            btns.Children.Add(delBtn);

            Grid.SetColumn(btns, 2);
            g.Children.Add(btns);

            row.Child = g;

            job.RowCard = row;
            job.ThumbnailImage = thumbImg;
            job.ThumbPlaceholder = thumbPlaceholder;
            job.FormatPillText = fmtTxt;
            job.StatusBadgeBorder = statusBadge;
            job.StatusBadgeText = statusTxt;
            job.PrintDimsText = dimsTxt;
            job.MetaText = metaTxt;
            job.Progress = pb;
            job.SaveBtn = saveBtn;
            job.FolderBtn = folderBtn;
            return job;
        }

        private void RunConversionAsync(JobItem job, string inputPath, string outDir, string explicitFilePath, OutputFormat fmt, ConversionOptions options)
        {
            Task.Run(delegate
            {
                ConversionResult res = ConversionService.ConvertFile(inputPath, outDir, explicitFilePath, fmt, options);
                Dispatcher.BeginInvoke(new Action(delegate { ApplyJobResult(job, res); }));
            });
        }

        private void RunUrlConversionAsync(JobItem job, string url, string outDir, string explicitFilePath, OutputFormat fmt, ConversionOptions options)
        {
            Task.Run(delegate
            {
                ConversionResult res;
                try
                {
                    string downloaded = ConversionService.DownloadUrlToTempFile(url);
                    Dispatcher.BeginInvoke(new Action(delegate { job.StatusBadgeText.Text = "Convertendo..."; }));
                    res = ConversionService.ConvertFile(downloaded, outDir, explicitFilePath, fmt, options);
                }
                catch (Exception ex)
                {
                    res = new ConversionResult { Success = false, ErrorMessage = "Erro ao baixar URL: " + ex.Message };
                }
                Dispatcher.BeginInvoke(new Action(delegate { ApplyJobResult(job, res); }));
            });
        }

        private void ApplyJobResult(JobItem job, ConversionResult res)
        {
            job.Result = res;
            job.State = res.Success ? JobState.Completed : JobState.Failed;
            job.Progress.Visibility = Visibility.Visible;
            job.Progress.IsIndeterminate = false;
            job.Progress.Maximum = 100;
            job.Progress.Value = 100;

            if (res.Success)
            {
                ProcessingStats st = res.Scene != null ? res.Scene.Stats : new ProcessingStats();
                Vec3 sz = st.Size;
                double maxDim = Math.Max(sz.X, Math.Max(sz.Y, sz.Z));

                if (st.IsWatertight)
                {
                    job.StatusBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(35, 16, 185, 129));
                    job.StatusBadgeText.Foreground = new SolidColorBrush(ColGreen);
                    job.StatusBadgeText.Text = "✓ Pronta p/ Imprimir";
                    job.Progress.Foreground = new SolidColorBrush(ColGreen);
                }
                else
                {
                    job.StatusBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, 245, 158, 11));
                    job.StatusBadgeText.Foreground = new SolidColorBrush(ColAmber);
                    int issues = st.OpenBoundaryEdges + st.NonManifoldEdges;
                    job.StatusBadgeText.Text = string.Format("⚠ {0} aresta(s) aberta(s)", issues);
                    job.Progress.Foreground = new SolidColorBrush(ColAmber);
                }

                string scaleHint = "";
                if (maxDim > 0 && maxDim < 3.0)
                    scaleHint = "   •   ⚠ Muito pequena (use Escala 10× ou 1000×)";
                else if (maxDim > 350.0)
                    scaleHint = "   •   ⚠ Maior que mesa padrão (use Ajustar maior lado)";

                job.PrintDimsText.Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225));
                job.PrintDimsText.Text = string.Format(
                    "📐 {0:0.#} × {1:0.#} × {2:0.#} mm   •   Volume: {3:0.##} cm³{4}",
                    sz.X, sz.Y, sz.Z, st.VolumeCm3, scaleHint);

                string texPart = st.EmbeddedTextures > 0 ? string.Format(" • {0} tex", st.EmbeddedTextures) : "";
                job.MetaText.Text = string.Format(
                    "{0} → {1}  •  {2:N0} triângulos • {3:N0} vértices{4}  •  {5:0.00}s",
                    ConversionService.FormatBytes(res.InputSizeBytes),
                    ConversionService.FormatBytes(res.OutputSizeBytes),
                    st.FinalTriangles,
                    st.FinalVertices,
                    texPart,
                    res.Elapsed.TotalSeconds);
                job.MetaText.ToolTip = "Salvo em: " + res.OutputPath;

                job.SaveBtn.IsEnabled = true;
                job.FolderBtn.IsEnabled = true;

                // Display rendered 3D thumbnail in queue row!
                if (res.ThumbnailPngBytes != null && res.ThumbnailPngBytes.Length > 0)
                {
                    try
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.StreamSource = new MemoryStream(res.ThumbnailPngBytes);
                        bi.EndInit();
                        bi.Freeze();
                        job.ThumbnailImage.Source = bi;
                        job.ThumbPlaceholder.Visibility = Visibility.Collapsed;
                    }
                    catch { }
                }
            }
            else
            {
                job.StatusBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, 239, 68, 68));
                job.StatusBadgeText.Foreground = new SolidColorBrush(ColRed);
                job.StatusBadgeText.Text = "Erro";
                job.Progress.Foreground = new SolidColorBrush(ColRed);
                job.PrintDimsText.Text = "Falha na conversão";
                job.MetaText.Text = res.ErrorMessage;
            }

            UpdateQueueSummary();
        }

        private void UpdateQueueSummary()
        {
            int total = _jobs.Count;
            int pending = 0;
            int running = 0;
            int done = 0;
            int ready = 0;
            int err = 0;

            for (int i = 0; i < _jobs.Count; i++)
            {
                JobItem j = _jobs[i];
                if (j.State == JobState.Pending) pending++;
                else if (j.State == JobState.Running) running++;
                else if (j.State == JobState.Completed)
                {
                    done++;
                    if (j.Result != null && j.Result.Scene != null && j.Result.Scene.Stats.IsWatertight) ready++;
                }
                else if (j.State == JobState.Failed) err++;
            }

            _emptyQueueState.Visibility = (total == 0) ? Visibility.Visible : Visibility.Collapsed;
            _queueHeaderText.Text = (total == 0)
                ? "Fila de Conversão"
                : string.Format("Fila de Conversão  ({0} arquivo(s){1}{2})",
                    total,
                    done > 0 ? (" • " + done + " concluído(s)") : "",
                    err > 0 ? (" • " + err + " erro") : "");

            _exportZipBtn.IsEnabled = done > 0;
            _clearQueueBtn.IsEnabled = total > 0 && running == 0;

            if (total == 0)
            {
                _convertBtn.IsEnabled = false;
                _convertBtn.Content = "▶  Converter";
            }
            else if (running > 0)
            {
                _convertBtn.IsEnabled = false;
                _convertBtn.Content = string.Format("⏳  Convertendo ({0})...", running);
            }
            else if (pending > 0)
            {
                _convertBtn.IsEnabled = true;
                _convertBtn.Content = (pending == 1)
                    ? "▶  Converter (1 arquivo)"
                    : string.Format("▶  Converter ({0} arquivos)", pending);
            }
            else
            {
                _convertBtn.IsEnabled = true;
                _convertBtn.Content = "↻  Reconverter Tudo";
            }

            if (done > 0)
            {
                _statsSummaryText.Text = string.Format("{0} convertido(s) • {1} estanque(s) prontas p/ fatiar", done, ready);
            }
            else if (pending > 0)
            {
                _statsSummaryText.Text = string.Format("{0} arquivo(s) aguardando conversão", pending);
            }
            else
            {
                _statsSummaryText.Text = "Compatível com Bambu, Prusa, Orca e Cura";
            }
        }

        private void SaveJobCopyAs(JobItem job)
        {
            if (job.Result == null || !job.Result.Success || !File.Exists(job.Result.OutputPath)) return;
            string ext = Path.GetExtension(job.Result.OutputPath).ToLowerInvariant();
            string filter = (ext == ".3mf") ? "Arquivo 3MF (*.3mf)|*.3mf"
                          : (ext == ".stl") ? "Arquivo STL Binário (*.stl)|*.stl"
                          : (ext == ".obj") ? "Arquivo OBJ (*.obj)|*.obj"
                          : "Todos (*.*)|*.*";

            SaveFileDialog dlg = new SaveFileDialog
            {
                FileName = Path.GetFileName(job.Result.OutputPath),
                Filter = filter
            };
            if (dlg.ShowDialog(this) == true)
                File.Copy(job.Result.OutputPath, dlg.FileName, true);
        }

        private void OnDownloadAllZipClick(object sender, RoutedEventArgs e)
        {
            List<string> paths = new List<string>();
            for (int i = 0; i < _jobs.Count; i++)
            {
                if (_jobs[i].Result != null && _jobs[i].Result.Success && File.Exists(_jobs[i].Result.OutputPath))
                    paths.Add(_jobs[i].Result.OutputPath);
            }
            if (paths.Count == 0) return;

            SaveFileDialog dlg = new SaveFileDialog
            {
                FileName = "3DForge_Impressao3D_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".zip",
                Filter = "Arquivo ZIP (*.zip)|*.zip"
            };
            if (dlg.ShowDialog(this) == true)
            {
                ConversionService.CreateBatchZip(paths, dlg.FileName);
                MessageBox.Show(this,
                    string.Format("{0} arquivo(s) exportado(s) em:\n{1}", paths.Count, dlg.FileName),
                    "Exportação ZIP Concluída", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
