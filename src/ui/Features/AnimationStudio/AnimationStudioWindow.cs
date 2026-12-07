
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Nikse.SubtitleEdit.Features.AnimationStudio;

public class AnimationStudioWindow : Window
{
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SubtitleAnimator");
    private static readonly string Python = Root + @"\.venv\Scripts\python.exe";
    private static readonly string Engine = Root + @"\animation_engine_v2.py";
    private static string FFmpeg { get { var folder = Path.Combine(Root, @".venv\Lib\site-packages\imageio_ffmpeg\binaries"); if (Directory.Exists(folder)) { var files = Directory.GetFiles(folder, "ffmpeg*.exe"); if (files.Length > 0) return files[0]; } throw new InvalidOperationException("FFmpeg is missing. Run the installation script first."); } }
    private static readonly string AssFile = Root + @"\studio_export.ass";
    private static readonly string WordsFile = Root + @"\words.json";
    private static readonly string SourceRecord = Root + @"\studio_audio_source.txt";

    private readonly ComboBox _preset = new()
    {
        ItemsSource = new[]
        {
            "Active Word Highlight",
            "Pop & Bounce",
            "Karaoke Box",
            "Single Word Impact",
            "Smooth Fade"
        },
        SelectedIndex = 1
    };

    private readonly TextBox _font = new() { Text = "Arial" };
    private readonly TextBox _size = new() { Text = "76" };
    private readonly TextBox _textColor = new() { Text = "FFFFFF" };
    private readonly TextBox _activeColor = new() { Text = "FFDD00" };
    private readonly TextBox _outlineColor = new() { Text = "000000" };
    private readonly TextBox _outline = new() { Text = "5" };
    private readonly TextBox _shadow = new() { Text = "1" };
    private readonly TextBox _group = new() { Text = "4" };
    private readonly TextBox _margin = new() { Text = "300" };

    private readonly ComboBox _position = new()
    {
        ItemsSource = new[]
        {
            "Bottom center",
            "Middle center",
            "Top center"
        },
        SelectedIndex = 0
    };

    private readonly ComboBox _quality = new()
    {
        ItemsSource = new[]
        {
            "Fast - CRF 20",
            "High - CRF 18",
            "Maximum - CRF 16"
        },
        SelectedIndex = 1
    };

    private readonly CheckBox _uppercase = new()
    {
        Content = "Uppercase",
        IsChecked = true
    };

    private readonly CheckBox _confirmCache = new()
    {
        Content = "I confirm cached timestamps match this media",
        IsChecked = false
    };

    private readonly TextBox _audio = new()
    {
        PlaceholderText = "Select audio or narration source"
    };

    private readonly TextBox _video = new()
    {
        PlaceholderText = "Select clean video"
    };

    private readonly TextBlock _status = new()
    {
        Text = "Ready",
        TextWrapping = TextWrapping.Wrap
    };

    private readonly ProgressBar _progress = new()
    {
        IsVisible = false,
        IsIndeterminate = true
    };

    private readonly TextBlock _preview = new()
    {
        FontSize = 22,
        FontWeight = FontWeight.Bold,
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(8, 8, 8, 55)
    };

    private readonly StackPanel _settings = new()
    {
        Spacing = 6,
        Margin = new Thickness(12)
    };

    private readonly StackPanel _actions = new()
    {
        Spacing = 6
    };

    public AnimationStudioWindow()
    {
        Title = "Subtitle Edit - Animation Studio V2";
        Width = 1080;
        Height = 660;
        MinWidth = 800;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var left = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Center
        };

        left.Children.Add(new TextBlock
        {
            Text = "STYLE PREVIEW",
            FontSize = 18,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center
        });

        left.Children.Add(new Border
        {
            Width = 225,
            Height = 400,
            Background = new SolidColorBrush(Color.Parse("#151515")),
            CornerRadius = new CornerRadius(8),
            Child = _preview
        });

        var refresh = MakeButton("Refresh style preview");
        refresh.Click += (_, _) => RefreshPreview();
        left.Children.Add(refresh);

        var previewButton = MakeButton("Play animated preview");
        previewButton.Click += async (_, _) =>
            await Busy(async () => await Render(true));

        left.Children.Add(previewButton);

        var openFolder = MakeButton("Open output folder");
        openFolder.Click += (_, _) => OpenFile(Root);
        left.Children.Add(openFolder);

        _settings.Children.Add(new TextBlock
        {
            Text = "ANIMATION SETTINGS",
            FontSize = 18,
            FontWeight = FontWeight.Bold
        });

        AddField("Animation preset", _preset);
        AddPair("Font family", _font, "Font size", _size);
        AddPair("Text color", _textColor, "Active color", _activeColor);
        AddPair("Outline color", _outlineColor, "Outline thickness", _outline);
        AddPair("Shadow", _shadow, "Words per group", _group);
        AddPair("Position", _position, "Vertical margin", _margin);

        _settings.Children.Add(_uppercase);

        AddBrowser("Audio or narration source", _audio, false);
        AddBrowser("Clean video source", _video, true);
        AddField("Export quality", _quality);

        _settings.Children.Add(_confirmCache);

        var generate = MakeButton("Generate word timestamps");
        generate.Click += async (_, _) =>
            await Busy(async () => await RunEngine(false));

        var exportAss = MakeButton("Export animated ASS");
        exportAss.Click += async (_, _) =>
            await Busy(async () =>
            {
                var path = await SavePath("Animated_Subtitles.ass", "ass");

                if (path == null)
                    return;

                await RunEngine(true);

                if (!Path.GetFullPath(path).Equals(
                    Path.GetFullPath(AssFile),
                    StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(AssFile, path, true);
                }

                _status.Text = "ASS exported:\n" + path;
            });

        var exportMp4 = MakeButton("Export animated MP4");
        exportMp4.Click += async (_, _) =>
            await Busy(async () => await Render(false));

        _actions.Children.Add(generate);
        _actions.Children.Add(exportAss);
        _actions.Children.Add(exportMp4);

        _settings.Children.Add(_actions);

        var right = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto")
        };

        var scroll = new ScrollViewer
        {
            Content = _settings
        };

        right.Children.Add(scroll);

        var footer = new StackPanel
        {
            Spacing = 5,
            Margin = new Thickness(12)
        };

        footer.Children.Add(_progress);
        footer.Children.Add(_status);

        Grid.SetRow(footer, 1);
        right.Children.Add(footer);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("280,*")
        };

        grid.Children.Add(left);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        Content = grid;

        _audio.TextChanged += (_, _) => _confirmCache.IsChecked = false;
        _video.TextChanged += (_, _) => _confirmCache.IsChecked = false;

        RefreshPreview();

        async Task Busy(Func<Task> work)
        {
            if (_progress.IsVisible)
                return;

            _settings.IsEnabled = false;
            previewButton.IsEnabled = false;
            _progress.IsVisible = true;

            try
            {
                await work();
            }
            catch (Exception ex)
            {
                _status.Text = "Error: " + ex.Message;
            }
            finally
            {
                _settings.IsEnabled = true;
                previewButton.IsEnabled = true;
                _progress.IsVisible = false;
            }
        }
    }

    private static Button MakeButton(string text)
    {
        return new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }

    private static StackPanel Field(string label, Control control)
    {
        var panel = new StackPanel { Spacing = 3 };

        panel.Children.Add(new TextBlock
        {
            Text = label
        });

        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        panel.Children.Add(control);

        return panel;
    }

    private void AddField(string label, Control control)
    {
        _settings.Children.Add(Field(label, control));
    }

    private void AddPair(
        string label1, Control control1,
        string label2, Control control2)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12,*")
        };

        var a = Field(label1, control1);
        var b = Field(label2, control2);

        grid.Children.Add(a);
        Grid.SetColumn(b, 2);
        grid.Children.Add(b);

        _settings.Children.Add(grid);
    }

    private void AddBrowser(string label, TextBox box, bool video)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };

        var browse = MakeButton("Browse...");

        browse.Click += async (_, _) =>
        {
            try
            {
                var files = await StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions
                    {
                        Title = label,
                        AllowMultiple = false,
                        FileTypeFilter = new[]
                        {
                            new FilePickerFileType(
                                video ? "Video files" : "Audio and video files")
                            {
                                Patterns = video
                                    ? new[] { "*.mp4", "*.mkv", "*.mov", "*.avi", "*.webm" }
                                    : new[] { "*.wav", "*.mp3", "*.m4a", "*.flac", "*.mp4", "*.mkv" }
                            }
                        }
                    });

                if (files.Count > 0)
                    box.Text = files[0].TryGetLocalPath();
            }
            catch (Exception ex)
            {
                _status.Text = ex.Message;
            }
        };

        grid.Children.Add(box);
        Grid.SetColumn(browse, 1);
        grid.Children.Add(browse);

        AddField(label, grid);
    }

    private async Task<string?> SavePath(string name, string extension)
    {
        var file = await StorageProvider.SaveFilePickerAsync(
            new FilePickerSaveOptions
            {
                Title = "Save output",
                SuggestedFileName = name,
                DefaultExtension = extension,
                ShowOverwritePrompt = true,
                FileTypeChoices = new[]
                {
                    new FilePickerFileType(extension.ToUpperInvariant())
                    {
                        Patterns = new[] { "*." + extension }
                    }
                }
            });

        return file?.TryGetLocalPath();
    }

    private void RefreshPreview()
    {
        try
        {
            var normal = new SolidColorBrush(
                Color.Parse("#" + (_textColor.Text ?? "FFFFFF").TrimStart('#')));

            var active = new SolidColorBrush(
                Color.Parse("#" + (_activeColor.Text ?? "FFDD00").TrimStart('#')));

            _preview.FontFamily = new FontFamily(_font.Text ?? "Arial");

            if (double.TryParse(_size.Text, out var size))
                _preview.FontSize = Math.Clamp(size * 225 / 1080, 8, 45);

            _preview.Inlines?.Clear();

            _preview.Inlines?.Add(
                new Avalonia.Controls.Documents.Run(
                    _uppercase.IsChecked == true ? "WHY YOUR " : "Why your ")
                {
                    Foreground = normal
                });

            _preview.Inlines?.Add(
                new Avalonia.Controls.Documents.Run(
                    _uppercase.IsChecked == true ? "BRAIN" : "brain")
                {
                    Foreground = active
                });

            _preview.VerticalAlignment = _position.SelectedIndex switch
            {
                1 => VerticalAlignment.Center,
                2 => VerticalAlignment.Top,
                _ => VerticalAlignment.Bottom
            };

            if (double.TryParse(_margin.Text, out var margin))
            {
                var m = Math.Clamp(margin * 400 / 1920, 0, 180);

                _preview.Margin = _position.SelectedIndex switch
                {
                    2 => new Thickness(8, m, 8, 8),
                    1 => new Thickness(8),
                    _ => new Thickness(8, 8, 8, m)
                };
            }

            _status.Text = "Style preview updated";
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
    }

    private static ProcessStartInfo CreateProcess(string executable)
    {
        return new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
    }

    private static void Args(ProcessStartInfo psi, params string[] values)
    {
        foreach (var value in values)
            psi.ArgumentList.Add(value);
    }

    private static async Task<string> Execute(ProcessStartInfo psi)
    {
        using var process = Process.Start(psi)
            ?? throw new Exception("Unable to start process");

        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        var output = await stdout;
        var errors = await stderr;

        if (process.ExitCode != 0)
            throw new Exception(errors);

        return output;
    }

    private async Task RunEngine(bool cached)
    {
        var audio = (_audio.Text ?? "").Trim().Trim('"');

        if (cached)
        {
            if (!File.Exists(WordsFile))
                throw new Exception("Generate word timestamps first.");

            if (_confirmCache.IsChecked != true)
                throw new Exception("Confirm that cached timestamps match the selected media.");

            if (File.Exists(SourceRecord))
            {
                var recorded = File.ReadAllText(SourceRecord).Trim();

                if (!string.Equals(recorded, audio,
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception(
                        "Audio source changed. Generate new timestamps first.");
                }
            }
        }
        else if (!File.Exists(audio))
        {
            throw new Exception("Select a valid audio file.");
        }

        var presets = new[]
        {
            "highlight", "bounce", "karaoke", "single", "fade"
        };

        if (!File.Exists(Python) || !File.Exists(Engine)) throw new InvalidOperationException("Animation Studio dependencies are missing. Run the installation script first."); var psi = CreateProcess(Python);

        Args(psi, Engine);

        if (cached)
            Args(psi, "--cached");
        else
        {
            if (File.Exists(SourceRecord))
                File.Delete(SourceRecord);

            _confirmCache.IsChecked = false;
            Args(psi, audio);
        }

        Args(psi,
            "--words", WordsFile,
            "--output", AssFile,
            "--preset", presets[Math.Max(0, _preset.SelectedIndex)],
            "--font", _font.Text ?? "Arial",
            "--size", _size.Text ?? "76",
            "--text-color", _textColor.Text ?? "FFFFFF",
            "--active-color", _activeColor.Text ?? "FFDD00",
            "--outline-color", _outlineColor.Text ?? "000000",
            "--outline", _outline.Text ?? "5",
            "--shadow", _shadow.Text ?? "1",
            "--group", _group.Text ?? "4",
            "--margin", _margin.Text ?? "300",
            "--position", _position.SelectedIndex switch
            {
                1 => "5",
                2 => "8",
                _ => "2"
            });

        if (_uppercase.IsChecked != true)
            Args(psi, "--original-case");

        _status.Text = cached
            ? "Generating animated subtitles..."
            : "Transcribing offline. Please wait...";

        var result = await Execute(psi);

        if (!cached)
        {
            File.WriteAllText(SourceRecord, audio);
            _confirmCache.IsChecked = true;
        }

        _status.Text = result;
    }

    private async Task Render(bool preview)
    {
        var video = (_video.Text ?? "").Trim().Trim('"');
        var audio = (_audio.Text ?? "").Trim().Trim('"');

        var hasVideo = File.Exists(video);

        if (!string.IsNullOrWhiteSpace(video) && !hasVideo)
            throw new Exception("Selected video does not exist.");

        if (!preview && !hasVideo)
            throw new Exception("Select a clean video before MP4 export.");

        if (!hasVideo && !File.Exists(audio))
            throw new Exception("Select an audio source.");

        string? output;

        if (preview)
        {
            output = Path.Combine(Root,
                "Studio_Preview_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".mp4");
        }
        else
        {
            output = await SavePath("Animated_Final.mp4", "mp4");
        }

        if (output == null)
            return;

        if (hasVideo && Path.GetFullPath(output).Equals(
            Path.GetFullPath(video), StringComparison.OrdinalIgnoreCase))
        {
            throw new Exception("Output cannot overwrite the original video.");
        }

        if (File.Exists(audio) && Path.GetFullPath(output).Equals(
            Path.GetFullPath(audio), StringComparison.OrdinalIgnoreCase))
        {
            throw new Exception("Output cannot overwrite the audio source.");
        }

        await RunEngine(true);

        var psi = CreateProcess(FFmpeg);

        Args(psi, "-hide_banner", "-loglevel", "error", "-nostdin", "-n");

        if (hasVideo)
        {
            Args(psi, "-i", video);
        }
        else
        {
            Args(psi,
                "-f", "lavfi",
                "-i", "color=c=0x151515:s=720x1280:r=30",
                "-i", audio);
        }

        var width = preview ? 720 : 1080;
        var height = preview ? 1280 : 1920;

        var filter =
            $"scale={width}:{height}:force_original_aspect_ratio=decrease," +
            $"pad={width}:{height}:(ow-iw)/2:(oh-ih)/2," +
            "setsar=1,ass=studio_export.ass";

        Args(psi, "-vf", filter);

        if (preview)
            Args(psi, "-t", "15");

        if (hasVideo)
            Args(psi, "-map", "0:v:0", "-map", "0:a?");
        else
            Args(psi, "-map", "0:v:0", "-map", "1:a:0", "-shortest");

        var crf = _quality.SelectedIndex switch
        {
            0 => "20",
            2 => "16",
            _ => "18"
        };

        Args(psi,
            "-c:v", "libx264",
            "-preset", preview ? "ultrafast" : "veryfast",
            "-crf", crf,
            "-threads", "2",
            "-pix_fmt", "yuv420p",
            "-r", "30",
            "-c:a", "aac",
            "-b:a", "192k",
            "-movflags", "+faststart",
            output);

        _status.Text = preview
            ? "Rendering 15-second preview..."
            : "Exporting full HD video. Please wait...";

        await Execute(psi);

        _status.Text = "Completed:\n" + output;

        OpenFile(output);
    }

    private static void OpenFile(string path)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }
}
