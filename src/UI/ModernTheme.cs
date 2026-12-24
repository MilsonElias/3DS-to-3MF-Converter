using System.Windows;
using System.Windows.Markup;

namespace ThreeDsToThreeMf.UI
{
    /// <summary>
    /// Modern Fluent/Studio dark theme ResourceDictionary (custom rounded buttons,
    /// pill toggle switches, dark combo boxes, inputs, and slim scrollbars).
    /// </summary>
    public static class ModernTheme
    {
        private const string ThemeXaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

    <!-- Palette -->
    <SolidColorBrush x:Key=""BgBase"" Color=""#0B0F19""/>
    <SolidColorBrush x:Key=""BgSurface"" Color=""#121826""/>
    <SolidColorBrush x:Key=""BgElevated"" Color=""#182135""/>
    <SolidColorBrush x:Key=""BgHover"" Color=""#1F2B45""/>
    <SolidColorBrush x:Key=""BorderSubtle"" Color=""#23304A""/>
    <SolidColorBrush x:Key=""BorderFocus"" Color=""#6366F1""/>
    <SolidColorBrush x:Key=""TextPrimary"" Color=""#F8FAFC""/>
    <SolidColorBrush x:Key=""TextSecondary"" Color=""#94A3B8""/>
    <SolidColorBrush x:Key=""TextMuted"" Color=""#64748B""/>
    <SolidColorBrush x:Key=""AccentIndigo"" Color=""#6366F1""/>
    <SolidColorBrush x:Key=""AccentCyan"" Color=""#06B6D4""/>
    <SolidColorBrush x:Key=""SuccessGreen"" Color=""#10B981""/>
    <SolidColorBrush x:Key=""DangerRed"" Color=""#EF4444""/>

    <LinearGradientBrush x:Key=""AccentGradient"" StartPoint=""0,0"" EndPoint=""1,0"">
        <GradientStop Color=""#6366F1"" Offset=""0""/>
        <GradientStop Color=""#06B6D4"" Offset=""1""/>
    </LinearGradientBrush>

    <LinearGradientBrush x:Key=""AccentGradientHover"" StartPoint=""0,0"" EndPoint=""1,0"">
        <GradientStop Color=""#7477F7"" Offset=""0""/>
        <GradientStop Color=""#22D3EE"" Offset=""1""/>
    </LinearGradientBrush>

    <!-- Primary Gradient Button -->
    <Style x:Key=""PrimaryButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""{StaticResource AccentGradient}""/>
        <Setter Property=""Foreground"" Value=""#FFFFFF""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""FontSize"" Value=""13.5""/>
        <Setter Property=""Padding"" Value=""18,10""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""BorderThickness"" Value=""0""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            CornerRadius=""8"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource AccentGradientHover}""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.88""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.42""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Ghost / Secondary Button -->
    <Style x:Key=""GhostButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""#182135""/>
        <Setter Property=""Foreground"" Value=""#E2E8F0""/>
        <Setter Property=""BorderBrush"" Value=""#283754""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Padding"" Value=""14,8""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""{TemplateBinding BorderThickness}""
                            CornerRadius=""8"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#22304D""/>
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#3B4E73""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#151E30""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.38""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Small Icon / Row Button -->
    <Style x:Key=""RowActionButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""#1C2740""/>
        <Setter Property=""Foreground"" Value=""#CBD5E1""/>
        <Setter Property=""BorderBrush"" Value=""#2A3958""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""FontSize"" Value=""11.5""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""Padding"" Value=""10,5""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""{TemplateBinding BorderThickness}""
                            CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#273657""/>
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.35""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Modern Pill Toggle Switch (CheckBox) -->
    <Style x:Key=""ModernToggle"" TargetType=""CheckBox"">
        <Setter Property=""Foreground"" Value=""#CBD5E1""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Margin"" Value=""0,5,0,5""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""CheckBox"">
                    <DockPanel LastChildFill=""True"" Background=""Transparent"">
                        <Border x:Name=""Track"" DockPanel.Dock=""Right"" Width=""36"" Height=""20""
                                CornerRadius=""10"" Background=""#23304A"" VerticalAlignment=""Center""
                                Margin=""10,0,0,0"">
                            <Border x:Name=""Thumb"" Width=""14"" Height=""14"" CornerRadius=""7""
                                    Background=""#94A3B8"" HorizontalAlignment=""Left""
                                    Margin=""3,0,3,0"" VerticalAlignment=""Center""/>
                        </Border>
                        <ContentPresenter VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
                    </DockPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsChecked"" Value=""True"">
                            <Setter TargetName=""Track"" Property=""Background"" Value=""#6366F1""/>
                            <Setter TargetName=""Thumb"" Property=""HorizontalAlignment"" Value=""Right""/>
                            <Setter TargetName=""Thumb"" Property=""Background"" Value=""#FFFFFF""/>
                        </Trigger>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Modern Dark TextBox -->
    <Style x:Key=""ModernTextBox"" TargetType=""TextBox"">
        <Setter Property=""Background"" Value=""#0E1422""/>
        <Setter Property=""Foreground"" Value=""#F8FAFC""/>
        <Setter Property=""CaretBrush"" Value=""#06B6D4""/>
        <Setter Property=""BorderBrush"" Value=""#273552""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""Padding"" Value=""10,7""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""TextBox"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""{TemplateBinding BorderThickness}""
                            CornerRadius=""7"">
                        <ScrollViewer x:Name=""PART_ContentHost"" Margin=""{TemplateBinding Padding}""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsKeyboardFocused"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#6366F1""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Modern Dark ComboBoxItem -->
    <Style TargetType=""ComboBoxItem"">
        <Setter Property=""Background"" Value=""#121826""/>
        <Setter Property=""Foreground"" Value=""#E2E8F0""/>
        <Setter Property=""Padding"" Value=""10,7""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBoxItem"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsHighlighted"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#253454""/>
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Modern Dark ComboBox -->
    <Style x:Key=""ModernComboBox"" TargetType=""ComboBox"">
        <Setter Property=""Foreground"" Value=""#F8FAFC""/>
        <Setter Property=""Background"" Value=""#0E1422""/>
        <Setter Property=""BorderBrush"" Value=""#273552""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBox"">
                    <Grid>
                        <ToggleButton x:Name=""ToggleButton"" Focusable=""False""
                                      IsChecked=""{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}""
                                      ClickMode=""Press"" Cursor=""Hand"">
                            <ToggleButton.Template>
                                <ControlTemplate TargetType=""ToggleButton"">
                                    <Border x:Name=""bd"" Background=""#0E1422"" BorderBrush=""#273552""
                                            BorderThickness=""1"" CornerRadius=""7"" Padding=""10,7"">
                                        <DockPanel>
                                            <TextBlock DockPanel.Dock=""Right"" Text=""▾"" Foreground=""#94A3B8""
                                                       VerticalAlignment=""Center"" Margin=""8,0,0,0""/>
                                            <Border/>
                                        </DockPanel>
                                    </Border>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property=""IsMouseOver"" Value=""True"">
                                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#475C85""/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter x:Name=""ContentSite"" IsHitTestVisible=""False""
                                          Content=""{TemplateBinding SelectionBoxItem}""
                                          ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                                          Margin=""11,7,28,7"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
                        <Popup x:Name=""Popup"" Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}""
                               AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                            <Border Margin=""0,4,0,0"" MinWidth=""{TemplateBinding ActualWidth}""
                                    MaxHeight=""240"" Background=""#121826""
                                    BorderBrush=""#2D3F61"" BorderThickness=""1"" CornerRadius=""8"">
                                <ScrollViewer VerticalScrollBarVisibility=""Auto"">
                                    <StackPanel IsItemsHost=""True""/>
                                </ScrollViewer>
                            </Border>
                        </Popup>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

</ResourceDictionary>";

        public static ResourceDictionary Create()
        {
            return (ResourceDictionary)XamlReader.Parse(ThemeXaml);
        }
    }
}
