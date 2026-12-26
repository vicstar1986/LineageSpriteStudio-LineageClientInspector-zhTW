using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace LineageSpriteStudio;

internal sealed class SprEditorPanel : UserControl
{
    private readonly PictureBox originalPreview = new()
    {
        Dock = DockStyle.Fill,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.FromArgb(28, 31, 38)
    };

    private readonly PictureBox modifiedPreview = new()
    {
        Dock = DockStyle.Fill,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.FromArgb(28, 31, 38)
    };

    private readonly Label originalInfo = new()
    {
        Dock = DockStyle.Bottom,
        Height = 78,
        Padding = new Padding(8),
        AutoEllipsis = true
    };

    private readonly Label modifiedInfo = new()
    {
        Dock = DockStyle.Bottom,
        Height = 78,
        Padding = new Padding(8),
        AutoEllipsis = true
    };

    private readonly NumericUpDown frame = new() { Minimum = 0, Maximum = 0, Width = 82 };
    private readonly Button autoPlay = new() { Text = "自動 ▶", AutoSize = true };
    private readonly Button extractFrame = new() { Text = "匯出目前影格 PNG", AutoSize = true };
    private readonly Button extractAll = new() { Text = "匯出全部影格 PNG", AutoSize = true };
    private readonly Button loadFramePng = new() { Text = "載入目前影格 PNG", AutoSize = true };
    private readonly Button loadPngFolder = new() { Text = "從 PNG 資料夾重建 SPR", AutoSize = true };
    private readonly Button loadModifiedSpr = new() { Text = "載入修改 SPR", AutoSize = true };
    private readonly Button tintAll = new() { Text = "整體 SPR 色彩測試", AutoSize = true };
    private readonly Button reset = new() { Text = "重設修改版", AutoSize = true };
    private readonly Button saveBack = new() { Text = "將目前修改 SPR 存回原始檔", AutoSize = true };
    private readonly Label frameInfo = new() { AutoSize = true, Margin = new Padding(8, 7, 0, 0) };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 120 };

    private byte[]? originalStored;
    private byte[]? originalDecoded;
    private byte[]? modifiedDecoded;
    private SprFormatInfo originalFormat = new(0, false, 0, 0);
    private bool originalWasZlib;
    private string displayName = "selected.spr";
    private string sourceInfo = "";
    private bool rendering;

    public Func<byte[], Task>? SaveBackAsync { get; set; }
    public Func<Task<bool>>? ExportAllFramesOverrideAsync { get; set; }

    public SprEditorPanel()
    {
        Dock = DockStyle.Fill;
        Visible = false;

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 115,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 115),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = false,
            Padding = new Padding(6)
        };

        toolbar.Controls.Add(new Label { Text = "影格", AutoSize = true, Margin = new Padding(3, 8, 2, 0) });
        toolbar.Controls.Add(frame);
        toolbar.Controls.Add(autoPlay);
        toolbar.Controls.Add(frameInfo);
        toolbar.Controls.Add(extractFrame);
        toolbar.Controls.Add(extractAll);
        toolbar.Controls.Add(loadFramePng);
        toolbar.Controls.Add(loadPngFolder);
        toolbar.Controls.Add(loadModifiedSpr);
        toolbar.Controls.Add(tintAll);
        toolbar.Controls.Add(reset);
        toolbar.Controls.Add(saveBack);

        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(originalPreview);
        left.Controls.Add(originalInfo);

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(modifiedPreview);
        right.Controls.Add(modifiedInfo);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 220
        };
        split.Resize += (_, _) =>
        {
            if (split.Width > 200)
            {
                int target = split.Width / 2;
                int min = split.Panel1MinSize;
                int max = split.Width - split.Panel2MinSize - split.SplitterWidth;
                if (max > min)
                    split.SplitterDistance = Math.Clamp(target, min, max);
            }
        };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);

        Controls.Add(split);
        Controls.Add(toolbar);
        toolbar.SendToBack();
        split.BringToFront();

        frame.ValueChanged += async (_, _) => await RenderAsync();
        autoPlay.Click += (_, _) => ToggleAutoPlay();
        timer.Tick += (_, _) => AdvanceFrame();

        extractFrame.Click += async (_, _) => await ExtractCurrentFrameAsync();
        extractAll.Click += async (_, _) => await ExtractAllFramesAsync();
        loadFramePng.Click += async (_, _) => await ReplaceCurrentFrameFromPngAsync();
        loadPngFolder.Click += async (_, _) => await RebuildFromPngFolderAsync();
        loadModifiedSpr.Click += async (_, _) => await LoadModifiedSprAsync();
        tintAll.Click += (_, _) => TintWholeSpr();
        reset.Click += async (_, _) => await ResetModifiedAsync();
        saveBack.Click += async (_, _) => await SaveBackToOriginalAsync();
    }

    public void LoadSpr(byte[] stored, string name, string source)
    {
        StopAutoPlay();

        originalStored = (byte[])stored.Clone();
        originalWasZlib = SpriteCodec.IsZlib(stored);
        originalDecoded = SpriteCodec.DecodeIfNeeded(stored);
        modifiedDecoded = (byte[])originalDecoded.Clone();

        originalFormat = SprInfo.Analyze(originalDecoded);
        displayName = string.IsNullOrWhiteSpace(name) ? "selected.spr" : Path.GetFileName(name);
        sourceInfo = source;

        frame.Minimum = 0;
        frame.Maximum = Math.Max(0, originalFormat.FrameCount - 1);
        frame.Value = 0;

        UpdateInfoLabels();
        Visible = true;
        BringToFront();

        _ = RenderAsync();

        if (originalFormat.FrameCount > 1)
            StartAutoPlay();
    }

    public void ClearSpr()
    {
        StopAutoPlay();
        originalStored = null;
        originalDecoded = null;
        modifiedDecoded = null;
        originalFormat = new SprFormatInfo(0, false, 0, 0);

        originalPreview.Image?.Dispose();
        originalPreview.Image = null;
        modifiedPreview.Image?.Dispose();
        modifiedPreview.Image = null;

        originalInfo.Text = "";
        modifiedInfo.Text = "";
        frameInfo.Text = "";
        Visible = false;
    }

    private void UpdateInfoLabels()
    {
        if (originalStored == null || originalDecoded == null || modifiedDecoded == null)
            return;

        var mod = SprInfo.Analyze(modifiedDecoded);

        originalInfo.Text =
            $"原始 SPR | {originalFormat.FrameCount} 影格 | " +
            $"{(originalFormat.IsPalette ? $"Palette {originalFormat.PaletteSize}" : "RGB555")} | " +
            $"Type {originalFormat.FrameType} | {(originalWasZlib ? "ZLIB" : "RAW")} | " +
            $"{originalStored.LongLength:N0} bytes\r\n位置: {sourceInfo}";

        byte[] modifiedStored = GetModifiedStoredBytes();
        modifiedInfo.Text =
            $"修改 SPR | {mod.FrameCount} 影格 | " +
            $"{(mod.IsPalette ? $"Palette {mod.PaletteSize}" : "RGB555")} | " +
            $"Type {mod.FrameType} | 儲存 {(originalWasZlib ? "ZLIB" : "RAW")} | " +
            $"{modifiedStored.LongLength:N0} bytes";

    }

    private byte[] GetModifiedStoredBytes()
    {
        if (modifiedDecoded == null)
            return Array.Empty<byte>();

        return originalWasZlib
            ? SpriteCodec.EncodeZlib(modifiedDecoded)
            : (byte[])modifiedDecoded.Clone();
    }

    private async Task RenderAsync()
    {
        if (originalDecoded == null || modifiedDecoded == null || rendering)
            return;

        rendering = true;
        try
        {
            int index = (int)frame.Value;
            byte[] org = originalDecoded;
            byte[] mod = modifiedDecoded;

            var pair = await Task.Run(() =>
            {
                Bitmap a = SprDecoder.DecodeFrame(org, index);
                Bitmap b = SprDecoder.DecodeFrame(mod, index);
                return (a, b);
            });

            originalPreview.Image?.Dispose();
            originalPreview.Image = pair.a;
            modifiedPreview.Image?.Dispose();
            modifiedPreview.Image = pair.b;

            frameInfo.Text = $"{index} / {Math.Max(0, originalFormat.FrameCount - 1)}";
        }
        catch (Exception ex)
        {
            modifiedInfo.Text = "SPR 影格顯示失敗: " + ex.Message;
            StopAutoPlay();
        }
        finally
        {
            rendering = false;
        }
    }

    private void ToggleAutoPlay()
    {
        if (timer.Enabled) StopAutoPlay();
        else StartAutoPlay();
    }

    private void StartAutoPlay()
    {
        if (frame.Maximum <= 0)
            return;

        timer.Start();
        autoPlay.Text = "停止 ■";
    }

    private void StopAutoPlay()
    {
        timer.Stop();
        autoPlay.Text = "自動 ▶";
    }

    private void AdvanceFrame()
    {
        if (rendering || originalDecoded == null)
            return;

        decimal next = frame.Value + 1;
        if (next > frame.Maximum)
            next = frame.Minimum;
        frame.Value = next;
    }

    private string GetSprExtractFolder()
    {
        string stem = Path.GetFileNameWithoutExtension(displayName);
        foreach (char c in Path.GetInvalidFileNameChars())
            stem = stem.Replace(c, '_');

        return Path.Combine(AppContext.BaseDirectory, "Extracted", "SPR", stem);
    }

    private async Task ExtractCurrentFrameAsync()
    {
        if (originalDecoded == null)
            return;

        try
        {
            string folder = GetSprExtractFolder();
            Directory.CreateDirectory(folder);
            int index = (int)frame.Value;
            string path = Path.Combine(folder, $"frame_{index:D3}.png");

            using Bitmap bmp = await Task.Run(() => SprDecoder.DecodeFrame(originalDecoded, index));
            bmp.Save(path, ImageFormat.Png);

            MessageBox.Show(this,
                $"已匯出目前原始影格。\n\n{path}",
                "匯出 SPR 影格",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "匯出 SPR 影格失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ExtractAllFramesAsync()
    {
        if (ExportAllFramesOverrideAsync != null && await ExportAllFramesOverrideAsync())
            return;

        if (originalDecoded == null)
            return;

        try
        {
            string folder = GetSprExtractFolder();
            Directory.CreateDirectory(folder);

            int count = originalFormat.FrameCount;
            for (int i = 0; i < count; i++)
            {
                using Bitmap bmp = await Task.Run(() => SprDecoder.DecodeFrame(originalDecoded, i));
                bmp.Save(Path.Combine(folder, $"frame_{i:D3}.png"), ImageFormat.Png);
            }

            MessageBox.Show(this,
                $"已將原始 SPR 全部 {count:N0} 個影格匯出為 PNG。\n\n{folder}",
                "匯出 SPR 全部影格",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "匯出 SPR 全部影格失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ReplaceCurrentFrameFromPngAsync()
    {
        if (modifiedDecoded == null || originalDecoded == null)
            return;

        using var dlg = new OpenFileDialog
        {
            Title = "選擇要套用到目前影格的 PNG",
            Filter = "PNG 圖片 (*.png)|*.png|圖片檔案|*.png;*.bmp;*.jpg;*.jpeg"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        int index = (int)frame.Value;

        try
        {
            using Bitmap expected = SprDecoder.DecodeFrame(originalDecoded, index);
            using var supplied = new Bitmap(dlg.FileName);

            if (supplied.Width != expected.Width || supplied.Height != expected.Height)
            {
                MessageBox.Show(this,
                    $"影格尺寸不一致。\n原始: {expected.Width}×{expected.Height}\n修改: {supplied.Width}×{supplied.Height}",
                    "已停止套用 PNG",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            string temp = Path.Combine(Path.GetTempPath(), "LineageInspectorSpr_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);

            try
            {
                var files = new List<string>(originalFormat.FrameCount);

                for (int i = 0; i < originalFormat.FrameCount; i++)
                {
                    string p = Path.Combine(temp, $"frame_{i:D3}.png");
                    if (i == index)
                    {
                        supplied.Save(p, ImageFormat.Png);
                    }
                    else
                    {
                        using Bitmap bmp = SprDecoder.DecodeFrame(modifiedDecoded, i);
                        bmp.Save(p, ImageFormat.Png);
                    }
                    files.Add(p);
                }

                modifiedDecoded = await Task.Run(() =>
                    SprEncoder.CreateFromPngs(files, originalFormat.IsPalette, originalFormat.FrameType));

                UpdateInfoLabels();
                await RenderAsync();
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.ToString(), "套用目前影格 PNG 失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RebuildFromPngFolderAsync()
    {
        if (originalDecoded == null)
            return;

        using var dlg = new FolderBrowserDialog
        {
            Description = $"請選擇包含 {originalFormat.FrameCount} 張 PNG 的資料夾。"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            var files = Directory.EnumerateFiles(dlg.SelectedPath)
                .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, NaturalPathComparer.Instance)
                .ToList();

            if (files.Count != originalFormat.FrameCount)
            {
                MessageBox.Show(this,
                    $"PNG 數量與原始 SPR 影格數不一致。\n原始 SPR: {originalFormat.FrameCount} 影格\nPNG: {files.Count} 張",
                    "已停止套用 PNG 資料夾",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            for (int i = 0; i < files.Count; i++)
            {
                using Bitmap expected = SprDecoder.DecodeFrame(originalDecoded, i);
                using var supplied = new Bitmap(files[i]);

                if (expected.Width != supplied.Width || expected.Height != supplied.Height)
                {
                    MessageBox.Show(this,
                        $"frame {i} 尺寸不一致。\n原始: {expected.Width}×{expected.Height}\nPNG: {supplied.Width}×{supplied.Height}\n檔案: {files[i]}",
                        "已停止套用 PNG 資料夾",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
            }

            var answer = MessageBox.Show(this,
                "將使用資料夾內所有 PNG 影格重新產生 SPR。\n" +
                "會保留原始的 Palette/RGB555 格式與 FrameType。\n確定要繼續嗎？",
                "重新產生 SPR",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
                return;

            modifiedDecoded = await Task.Run(() =>
                SprEncoder.CreateFromPngs(files, originalFormat.IsPalette, originalFormat.FrameType));

            UpdateInfoLabels();
            await RenderAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.ToString(), "PNG 資料夾重新產生 SPR 失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task LoadModifiedSprAsync()
    {
        if (originalDecoded == null)
            return;

        using var dlg = new OpenFileDialog
        {
            Title = "選擇修改後的 SPR",
            Filter = "SPR 檔案 (*.spr)|*.spr|所有檔案|*.*"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            byte[] raw = await File.ReadAllBytesAsync(dlg.FileName);
            byte[] decoded = SpriteCodec.DecodeIfNeeded(raw);
            var info = SprInfo.Analyze(decoded);

            if (info.FrameCount != originalFormat.FrameCount)
            {
                MessageBox.Show(this,
                    $"影格數量不一致。\n原始 SPR: {originalFormat.FrameCount}\n修改 SPR: {info.FrameCount}",
                    "已停止套用修改 SPR",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            modifiedDecoded = decoded;
            UpdateInfoLabels();
            await RenderAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.ToString(), "讀取修改後的 SPR 失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void TintWholeSpr()
    {
        if (originalDecoded == null)
            return;

        using var dlg = new ColorDialog
        {
            FullOpen = true,
            Color = Color.CornflowerBlue
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            modifiedDecoded = SprBinaryColorEditor.TintAll(originalDecoded, dlg.Color, 0.42f);
            UpdateInfoLabels();
            _ = RenderAsync();

            modifiedInfo.Text += $"\r\n整體色彩測試: {ColorTranslator.ToHtml(dlg.Color)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.ToString(), "SPR 色彩測試失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ResetModifiedAsync()
    {
        if (originalDecoded == null)
            return;

        modifiedDecoded = (byte[])originalDecoded.Clone();
        UpdateInfoLabels();
        await RenderAsync();
    }

    private async Task SaveBackToOriginalAsync()
    {
        if (modifiedDecoded == null || SaveBackAsync == null)
            return;

        var answer = MessageBox.Show(this,
            $"將目前修改的 SPR 存回原始檔案。\n\n{displayName}\n\n儲存前會自動建立原始檔備份。",
            "儲存修改後的 SPR 至原始檔",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (answer != DialogResult.Yes)
            return;

        try
        {
            StopAutoPlay();
            byte[] stored = GetModifiedStoredBytes();
            await SaveBackAsync(stored);

            originalStored = (byte[])stored.Clone();
            originalDecoded = (byte[])modifiedDecoded.Clone();
            originalFormat = SprInfo.Analyze(originalDecoded);

            UpdateInfoLabels();
            await RenderAsync();

            MessageBox.Show(this,
                "已將修改後的 SPR 存回原始檔案。",
                "SPR 儲存完成",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.ToString(), "SPR 原始檔儲存失敗",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Dispose();
            originalPreview.Image?.Dispose();
            modifiedPreview.Image?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class NaturalPathComparer : IComparer<string>
    {
        public static readonly NaturalPathComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            x ??= "";
            y ??= "";

            string ax = Path.GetFileName(x);
            string ay = Path.GetFileName(y);

            var a = Regex.Split(ax, "(\\d+)");
            var b = Regex.Split(ay, "(\\d+)");
            int count = Math.Min(a.Length, b.Length);

            for (int i = 0; i < count; i++)
            {
                bool an = long.TryParse(a[i], out long av);
                bool bn = long.TryParse(b[i], out long bv);

                int cmp;
                if (an && bn) cmp = av.CompareTo(bv);
                else cmp = string.Compare(a[i], b[i], StringComparison.OrdinalIgnoreCase);

                if (cmp != 0) return cmp;
            }

            return a.Length.CompareTo(b.Length);
        }
    }
}

internal static class SprBinaryColorEditor
{
    public static byte[] TintAll(byte[] source, Color tint, float blend)
    {
        if (source == null || source.Length == 0)
            throw new InvalidDataException("SPR 資料為空。");

        byte[] data = (byte[])source.Clone();
        int p = 0;
        int first = data[p++];

        if (first == 255)
        {
            if (p >= data.Length)
                throw new InvalidDataException("SPR 調色盤標頭 (palette header) 無效。");

            int storedCount = data[p++];
            int paletteCount = storedCount == 0 ? 256 : storedCount;

            if (p + paletteCount * 2 > data.Length)
                throw new InvalidDataException("SPR 調色盤 (palette) 範圍無效。");

            for (int i = 0; i < paletteCount; i++)
            {
                ushort c = BitConverter.ToUInt16(data, p);
                ushort changed = Tint555(c, tint, blend);
                data[p] = (byte)(changed & 0xFF);
                data[p + 1] = (byte)(changed >> 8);
                p += 2;
            }

            return data;
        }

        int frameCount = first;
        if (frameCount <= 0 || frameCount > 254)
            throw new InvalidDataException("SPR 影格數量無效。");

        for (int i = 0; i < frameCount; i++)
        {
            if (p + 14 > data.Length)
                throw new InvalidDataException("SPR 影格標頭 (frame header) 已截斷。");

            int blockCount = BitConverter.ToUInt16(data, p + 12);
            p += 14;

            int defsSize = checked(blockCount * 5);
            if (p + defsSize > data.Length)
                throw new InvalidDataException("SPR 影格區塊定義 (frame block) 已截斷。");

            p += defsSize;
        }

        if (p + 4 > data.Length)
            throw new InvalidDataException("缺少 SPR 區塊表 (block table)。");

        int blockCountTotal = BitConverter.ToInt32(data, p);
        p += 4;

        if (blockCountTotal < 0 || blockCountTotal > 1_000_000)
            throw new InvalidDataException("SPR 區塊表 (block table) 大小無效。");

        if (p + blockCountTotal * 4L + 4 > data.Length)
            throw new InvalidDataException("SPR 區塊偏移表 (block offset table) 已截斷。");

        int[] offsets = new int[blockCountTotal];
        for (int i = 0; i < blockCountTotal; i++)
        {
            offsets[i] = BitConverter.ToInt32(data, p);
            p += 4;
        }

        _ = BitConverter.ToInt32(data, p);
        p += 4;
        int dataStart = p;

        foreach (int off in offsets)
        {
            int q = checked(dataStart + off);
            if (q < dataStart || q + 4 > data.Length)
                continue;

            _ = data[q++];
            _ = data[q++];
            _ = data[q++];
            int lineCount = data[q++];

            for (int line = 0; line < lineCount; line++)
            {
                if (q >= data.Length) break;
                int segCount = data[q++];

                for (int seg = 0; seg < segCount; seg++)
                {
                    if (q + 2 > data.Length) break;

                    _ = data[q++];
                    int pixelCount = data[q++];

                    for (int px = 0; px < pixelCount; px++)
                    {
                        if (q + 2 > data.Length) break;

                        ushort c = BitConverter.ToUInt16(data, q);
                        ushort changed = Tint555(c, tint, blend);
                        data[q] = (byte)(changed & 0xFF);
                        data[q + 1] = (byte)(changed >> 8);
                        q += 2;
                    }
                }
            }
        }

        return data;
    }

    private static ushort Tint555(ushort c, Color tint, float blend)
    {
        int r5 = (c >> 10) & 0x1F;
        int g5 = (c >> 5) & 0x1F;
        int b5 = c & 0x1F;

        int r = (r5 << 3) | (r5 >> 2);
        int g = (g5 << 3) | (g5 >> 2);
        int b = (b5 << 3) | (b5 >> 2);

        int nr = (int)Math.Clamp(r * (1f - blend) + tint.R * blend, 0, 255);
        int ng = (int)Math.Clamp(g * (1f - blend) + tint.G * blend, 0, 255);
        int nb = (int)Math.Clamp(b * (1f - blend) + tint.B * blend, 0, 255);

        return (ushort)(((nr >> 3) << 10) | ((ng >> 3) << 5) | (nb >> 3));
    }
}
