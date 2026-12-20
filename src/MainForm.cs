using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Threading;
using System.Windows.Forms;

namespace KrupnyShrift
{
    public class MainForm : Form
    {
        const string DonateUrl = "https://dalink.to/olegche";
        const string ContactUrl = "https://t.me/PravDoruB";
        const int MinPt = 8, MaxPt = 32;

        static readonly string[] Recommended =
            { "Segoe UI", "Arial", "Verdana", "Tahoma", "Calibri", "Trebuchet MS", "Georgia", "Times New Roman" };

        static readonly Color Ink = Color.FromArgb(25, 25, 25);
        static readonly Color Accent = Color.FromArgb(0, 122, 61);
        static readonly Color Error = Color.FromArgb(190, 30, 30);
        static readonly Color TgBlue = Color.FromArgb(42, 171, 238);
        static readonly Color Soft = Color.FromArgb(232, 232, 228);

        readonly Font fBase = new Font("Segoe UI", 15f);
        readonly Font fBig = new Font("Segoe UI", 18f, FontStyle.Bold);
        readonly Font fHuge = new Font("Segoe UI", 22f, FontStyle.Bold);
        readonly Font fTitle = new Font("Segoe UI", 26f, FontStyle.Bold);

        int sizePt = 12;
        int wrapW;
        FlowLayoutPanel main;
        Label sizeValue, preview, status;
        Font previewFont;
        ComboBox fontBox;
        CheckBox boldBox, cbIcons, cbMenus, cbCaptions, cbMessages, cbStatus;
        Button applyBtn, undoBtn, standardBtn, explorerBtn;
        Panel updateBar;
        Label updateText;
        Button updateBtn, updateLater;
        Updater.Info pendingUpdate;

        static int S(int v) { return (int)Math.Round(v * NativeFonts.Dpi / 96.0); }

        public MainForm()
        {
            Text = "Крупный шрифт " + AppInfo.Version;
            AutoScaleMode = AutoScaleMode.None;
            Font = fBase;
            BackColor = Color.FromArgb(250, 250, 246);
            ForeColor = Ink;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(S(1080), wa.Width), Math.Min(S(1000), wa.Height));
            MinimumSize = new Size(Math.Min(S(640), wa.Width), Math.Min(S(420), wa.Height));
            wrapW = S(980);

            main = new FlowLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.FlowDirection = FlowDirection.TopDown;
            main.WrapContents = false;
            main.AutoScroll = true;
            main.Padding = new Padding(S(26), S(14), S(26), S(26));
            Controls.Add(main);
            BuildUpdateBar();
            Controls.Add(updateBar); // добавлен после main — встаёт сверху

            Add(new Label { Text = "Крупный шрифт", Font = fTitle, AutoSize = true, Margin = new Padding(0, 0, 0, S(4)) });
            Add(Para("Делает крупнее надписи в окнах Windows: имена файлов, папок и ярлыков, меню, заголовки окон, " +
                     "сообщения и подсказки. Выберите размер и нажмите зелёную кнопку «Применить»."));

            // 1. Размер
            Add(Heading("1. Размер букв"));
            var r = Row();
            var minus = Btn("−", Color.White, Ink, fHuge);
            minus.MinimumSize = new Size(S(70), S(60));
            minus.Click += delegate { SetSize(sizePt - 1); };
            sizeValue = new Label
            {
                AutoSize = false, Size = new Size(S(96), S(60)), TextAlign = ContentAlignment.MiddleCenter,
                Font = fHuge, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, Margin = new Padding(0, S(4), S(10), S(4))
            };
            var plus = Btn("+", Color.White, Ink, fHuge);
            plus.MinimumSize = new Size(S(70), S(60));
            plus.Click += delegate { SetSize(sizePt + 1); };
            var hint = Lbl("пунктов  (обычно в Windows — 9)");
            hint.Margin = new Padding(S(6), S(18), 0, 0);
            r.Controls.AddRange(new Control[] { minus, sizeValue, plus, hint });
            Add(r);

            r = Row();
            AddPreset(r, "Обычный", 9);
            AddPreset(r, "Крупный", 12);
            AddPreset(r, "Очень крупный", 16);
            AddPreset(r, "Огромный", 20);
            Add(r);

            // 2. Шрифт
            Add(Heading("2. Вид букв"));
            r = Row();
            fontBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Width = S(400), Font = fBase,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = S(36), MaxDropDownItems = 10,
                Margin = new Padding(0, S(6), S(16), S(4))
            };
            fontBox.DrawItem += DrawFontItem;
            fontBox.SelectedIndexChanged += delegate { UpdatePreview(); };
            boldBox = Toggle("Жирные буквы", false);
            boldBox.CheckedChanged += delegate { UpdatePreview(); };
            r.Controls.AddRange(new Control[] { fontBox, boldBox });
            Add(r);

            // Образец
            Add(Heading("Так будут выглядеть надписи:"));
            preview = new Label
            {
                AutoSize = true, MinimumSize = new Size(wrapW, 0), MaximumSize = new Size(wrapW, 0),
                BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(S(14)),
                UseMnemonic = false,
                Text = "Документы     Фотографии внуков     Письмо.docx\r\n" +
                       "Файл   Правка   Вид   Справка\r\n" +
                       "C:\\Users\\Пользователь\\Документы\\Рецепты"
            };
            Add(preview);

            // 3. Что менять
            Add(Heading("3. Что увеличить"));
            cbIcons = Toggle("Имена файлов, папок и ярлыков (Проводник, рабочий стол)", true);
            cbMenus = Toggle("Меню (Файл, Правка, Вид…)", true);
            cbCaptions = Toggle("Заголовки окон", true);
            cbMessages = Toggle("Сообщения и окна с вопросами", true);
            cbStatus = Toggle("Всплывающие подсказки и строка состояния", true);
            foreach (var c in new[] { cbIcons, cbMenus, cbCaptions, cbMessages, cbStatus }) Add(c);

            // Применить
            applyBtn = Btn("ПРИМЕНИТЬ", Accent, Color.White, fHuge);
            applyBtn.MinimumSize = new Size(S(340), S(76));
            applyBtn.Margin = new Padding(0, S(22), 0, S(8));
            applyBtn.Click += delegate { DoApply(); };
            Add(applyBtn);

            r = Row();
            undoBtn = Btn("Вернуть как было до программы", Soft, Ink, fBase);
            undoBtn.Click += delegate { DoUndo(); };
            standardBtn = Btn("Как в Windows по умолчанию", Soft, Ink, fBase);
            standardBtn.Click += delegate { DoStandard(); };
            r.Controls.AddRange(new Control[] { undoBtn, standardBtn });
            Add(r);

            status = Para("");
            status.Font = fBig;
            status.Margin = new Padding(0, S(8), 0, S(4));
            Add(status);

            explorerBtn = Btn("Обновить окна папок (перезапустить Проводник)", Soft, Ink, fBase);
            explorerBtn.Click += delegate { DoRestartExplorer(); };
            explorerBtn.Visible = false;
            Add(explorerBtn);

            // Ещё способы
            Add(Heading("Ещё способы увеличить всё сразу"));
            Add(Para("Эти кнопки открывают настройки самой Windows:"));
            r = Row();
            AddLink(r, "Весь текст Windows крупнее", "ms-settings:easeofaccess-display");
            AddLink(r, "Масштаб всего экрана", "ms-settings:display");
            AddLink(r, "Крупный указатель мыши", "ms-settings:easeofaccess-cursorandpointersize");
            Add(r);
            Add(Para("Совет: в браузере и во многих программах всё увеличивается так — держите клавишу Ctrl " +
                     "и крутите колёсико мыши. Ctrl и 0 — вернуть обычный размер. Некоторые программы рисуют " +
                     "надписи сами, и настройки Windows на них не действуют — в них помогает именно Ctrl и колёсико."));

            // Автор
            r = Row();
            r.Margin = new Padding(0, S(24), 0, 0);
            var donate = Btn("♥  Помощь проекту", Color.FromArgb(255, 196, 0), Ink, fBase);
            donate.Click += delegate { Open(DonateUrl); };
            var contact = Btn("Контакты", TgBlue, Color.White, fBase);
            contact.Image = PlaneIcon(S(24), Color.White);
            contact.ImageAlign = ContentAlignment.MiddleLeft;
            contact.TextImageRelation = TextImageRelation.ImageBeforeText;
            contact.Click += delegate { Open(ContactUrl); };
            var ver = Lbl("Версия " + AppInfo.Version);
            ver.ForeColor = Color.Gray;
            ver.Margin = new Padding(S(10), S(16), 0, 0);
            r.Controls.AddRange(new Control[] { donate, contact, ver });
            Add(r);

            LoadFromSystem();
            Shown += delegate { CheckUpdatesAsync(); };
        }

        // ---------- Построение интерфейса ----------

        void Add(Control c) { main.Controls.Add(c); }

        Label Heading(string text)
        {
            return new Label { Text = text, Font = fBig, AutoSize = true, Margin = new Padding(0, S(20), 0, S(6)) };
        }

        Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, UseMnemonic = false };
        }

        Label Para(string text)
        {
            return new Label { Text = text, AutoSize = true, MaximumSize = new Size(wrapW, 0), UseMnemonic = false, Margin = new Padding(0, S(2), 0, S(6)) };
        }

        FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true, MaximumSize = new Size(wrapW + S(20), 0), Margin = new Padding(0)
            };
        }

        Button Btn(string text, Color back, Color fore, Font f)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Font = f,
                Padding = new Padding(S(14), S(6), S(14), S(6)), Margin = new Padding(0, S(4), S(10), S(4)),
                Cursor = Cursors.Hand, UseVisualStyleBackColor = false, UseMnemonic = false
            };
            b.MinimumSize = new Size(0, S(56));
            b.FlatAppearance.BorderColor = ControlPaint.Dark(back, 0.2f);
            return b;
        }

        CheckBox Toggle(string text, bool on)
        {
            var c = new CheckBox
            {
                Appearance = Appearance.Button, AutoSize = true, FlatStyle = FlatStyle.Flat, Tag = text, Font = fBase,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(S(10), S(6), S(16), S(6)),
                Margin = new Padding(0, S(4), S(8), S(4)), Cursor = Cursors.Hand, UseMnemonic = false
            };
            c.FlatAppearance.BorderColor = Color.FromArgb(170, 170, 170);
            c.CheckedChanged += delegate { PaintToggle(c); };
            c.Checked = on;
            PaintToggle(c);
            // AutoSize у флажка-кнопки считает размер неверно — задаём сами.
            c.AutoSize = false;
            Size t = TextRenderer.MeasureText("☑  " + text, fBase);
            c.Size = new Size(t.Width + c.Padding.Horizontal + S(16), Math.Max(S(52), t.Height + c.Padding.Vertical + S(10)));
            return c;
        }

        static void PaintToggle(CheckBox c)
        {
            c.Text = (c.Checked ? "☑  " : "☐  ") + (string)c.Tag;
            c.BackColor = c.Checked ? Color.FromArgb(206, 238, 214) : Color.FromArgb(238, 238, 238);
            c.FlatAppearance.CheckedBackColor = Color.FromArgb(206, 238, 214);
        }

        void AddPreset(FlowLayoutPanel r, string name, int pt)
        {
            var b = Btn(name + " — " + pt, Color.White, Ink, fBase);
            b.Click += delegate { SetSize(pt); };
            r.Controls.Add(b);
        }

        void AddLink(FlowLayoutPanel r, string name, string uri)
        {
            var b = Btn(name, Color.White, Ink, fBase);
            b.Click += delegate { Open(uri); };
            r.Controls.Add(b);
        }

        void BuildUpdateBar()
        {
            updateBar = new Panel { Dock = DockStyle.Top, Height = S(84), BackColor = Color.FromArgb(255, 240, 190), Visible = false };
            var f = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(S(20), S(10), S(10), 0) };
            updateText = new Label { AutoSize = true, Font = fBig, Margin = new Padding(0, S(14), S(16), 0), UseMnemonic = false };
            updateBtn = Btn("Обновить", Accent, Color.White, fBig);
            updateBtn.Click += delegate { DoUpdate(); };
            updateLater = Btn("Не сейчас", Soft, Ink, fBase);
            updateLater.Click += delegate { updateBar.Visible = false; };
            f.Controls.AddRange(new Control[] { updateText, updateBtn, updateLater });
            updateBar.Controls.Add(f);
        }

        static Bitmap PlaneIcon(int size, Color color)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            using (var br = new SolidBrush(color))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float k = size / 24f;
                PointF[] pts =
                {
                    new PointF(1.5f, 11.2f), new PointF(22f, 3f), new PointF(18.4f, 20.6f), new PointF(12.4f, 16.4f),
                    new PointF(9.4f, 19.6f), new PointF(9f, 15.2f), new PointF(17.2f, 7.6f), new PointF(7.6f, 13.8f)
                };
                for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(pts[i].X * k, pts[i].Y * k);
                g.FillPolygon(br, pts);
            }
            return bmp;
        }

        void DrawFontItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0) return;
            string name = (string)fontBox.Items[e.Index];
            Color fore = (e.State & DrawItemState.Selected) != 0 ? SystemColors.HighlightText : Ink;
            using (Font f = SafeFont(name, 15f, FontStyle.Regular))
                TextRenderer.DrawText(e.Graphics, name, f, e.Bounds, fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }

        static Font SafeFont(string face, float pt, FontStyle style)
        {
            try { return new Font(face, pt, style, GraphicsUnit.Point); }
            catch (Exception)
            {
                try { return new Font(face, pt, FontStyle.Regular, GraphicsUnit.Point); }
                catch (Exception) { return new Font("Segoe UI", pt, style, GraphicsUnit.Point); }
            }
        }

        // ---------- Логика ----------

        void LoadFromSystem()
        {
            var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var fc = new InstalledFontCollection())
                foreach (FontFamily ff in fc.Families) installed.Add(ff.Name);

            LOGFONT lf;
            try { lf = NativeFonts.GetIconFont(); }
            catch (Exception) { lf = new LOGFONT { lfFaceName = "Segoe UI", lfHeight = -NativeFonts.PtToPx(9), lfWeight = 400 }; }

            fontBox.Items.Clear();
            foreach (string f in Recommended)
                if (installed.Contains(f)) fontBox.Items.Add(f);
            string cur = string.IsNullOrEmpty(lf.lfFaceName) ? "Segoe UI" : lf.lfFaceName;
            int idx = -1;
            for (int i = 0; i < fontBox.Items.Count; i++)
                if (string.Equals((string)fontBox.Items[i], cur, StringComparison.OrdinalIgnoreCase)) idx = i;
            if (idx < 0) { fontBox.Items.Insert(0, cur); idx = 0; }
            fontBox.SelectedIndex = idx;

            boldBox.Checked = lf.lfWeight >= 600;
            undoBtn.Enabled = NativeFonts.HasBackup;
            SetSize(NativeFonts.HeightToPt(lf.lfHeight));
        }

        void SetSize(int pt)
        {
            sizePt = Math.Max(MinPt, Math.Min(MaxPt, pt));
            UpdatePreview();
        }

        void UpdatePreview()
        {
            if (preview == null || fontBox == null) return;
            sizeValue.Text = sizePt.ToString();
            string face = fontBox.SelectedItem as string ?? "Segoe UI";
            Font old = previewFont;
            previewFont = SafeFont(face, sizePt, boldBox.Checked ? FontStyle.Bold : FontStyle.Regular);
            preview.Font = previewFont;
            if (old != null) old.Dispose();
        }

        FontChoice CurrentChoice()
        {
            var c = new FontChoice();
            c.Face = fontBox.SelectedItem as string ?? "Segoe UI";
            c.Pt = sizePt;
            c.Bold = boldBox.Checked;
            c.Icons = cbIcons.Checked; c.Menus = cbMenus.Checked; c.Captions = cbCaptions.Checked;
            c.Messages = cbMessages.Checked; c.Status = cbStatus.Checked;
            return c;
        }

        void SetStatus(string text, bool ok)
        {
            status.Text = text;
            status.ForeColor = ok ? Accent : Error;
        }

        void RunInBackground(string busyText, Func<bool> work, string doneText)
        {
            applyBtn.Enabled = undoBtn.Enabled = standardBtn.Enabled = explorerBtn.Enabled = false;
            UseWaitCursor = true;
            SetStatus(busyText, true);
            status.ForeColor = Ink;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                bool inTime = true;
                try { inTime = work(); }
                catch (Exception ex) { err = ex.Message; }
                BeginInvoke((Action)delegate
                {
                    UseWaitCursor = false;
                    Cursor.Current = Cursors.Default;
                    applyBtn.Enabled = standardBtn.Enabled = explorerBtn.Enabled = true;
                    if (err == null)
                    {
                        LoadFromSystem();
                        SetStatus(inTime ? doneText : doneText + " " + SlowTail, true);
                        explorerBtn.Visible = true;
                    }
                    else
                    {
                        undoBtn.Enabled = NativeFonts.HasBackup;
                        SetStatus("Не получилось: " + err, false);
                    }
                });
            });
        }

        const string Busy = "Применяю… Подождите несколько секунд.";
        const string Done = "Готово! " + DoneTail;
        const string SlowTail = "(Какая-то программа долго не отвечала — её окно обновится, когда её закроют и откроют снова.)";
        const string DoneTail = "Если в открытых папках имена наезжают друг на друга — нажмите кнопку ниже или закройте папку " +
                            "и откройте снова. Если что-то не изменилось — выйдите из Windows и войдите снова (или перезагрузите компьютер).";

        void DoApply()
        {
            FontChoice c = CurrentChoice();
            if (!c.Icons && !c.AnyMetrics)
            {
                SetStatus("Отметьте в пункте 3 хотя бы одну строчку — что увеличить.", false);
                return;
            }
            RunInBackground(Busy, delegate { NativeFonts.EnsureBackup(); return NativeFonts.Apply(c); }, Done);
        }

        void DoUndo()
        {
            if (!NativeFonts.HasBackup) return;
            RunInBackground(Busy, delegate { return NativeFonts.RestoreBackup(); }, "Вернул шрифты, какие были до программы. " + DoneTail);
        }

        void DoStandard()
        {
            RunInBackground(Busy, delegate { NativeFonts.EnsureBackup(); return NativeFonts.Apply(FontChoice.WindowsDefault()); },
                "Поставил обычные шрифты Windows. " + DoneTail);
        }

        void DoRestartExplorer()
        {
            RunInBackground("Перезапускаю Проводник… Панель задач на пару секунд пропадёт — так и должно быть.",
                delegate { ExplorerRestart.Run(); return true; },
                "Проводник перезапущен — открытые папки откроются заново уже с новыми расстояниями.");
        }

        static void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть:\n" + url + "\n\n" + ex.Message, "Крупный шрифт");
            }
        }

        // ---------- Обновление ----------

        void CheckUpdatesAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                Updater.Info info = null;
                try { info = Updater.Check(); } catch (Exception) { }
                if (info == null || IsDisposed) return;
                try { BeginInvoke((Action)delegate { ShowUpdate(info); }); } catch (Exception) { }
            });
        }

        public void ShowUpdate(Updater.Info info)
        {
            pendingUpdate = info;
            updateText.Text = "Есть новая версия " + info.Version.ToString(2) + ". Обновить?";
            updateBar.Visible = true;
        }

        void DoUpdate()
        {
            if (pendingUpdate == null) return;
            updateBtn.Enabled = updateLater.Enabled = false;
            updateText.Text = "Скачиваю обновление…";
            Updater.Info info = pendingUpdate;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string newExe = Updater.Download(info);
                    Updater.Install(newExe);
                    BeginInvoke((Action)delegate { Application.Exit(); });
                }
                catch (Exception ex)
                {
                    BeginInvoke((Action)delegate
                    {
                        updateText.Text = "Не удалось обновить: " + ex.Message;
                        updateBtn.Enabled = updateLater.Enabled = true;
                    });
                }
            });
        }

        // ---------- Для самопроверки ----------

        public Bitmap RenderAll()
        {
            main.AutoScroll = false;
            main.Dock = DockStyle.None;
            Size pref = main.GetPreferredSize(new Size(ClientSize.Width, 0));
            main.Size = new Size(Math.Max(pref.Width, ClientSize.Width), pref.Height);
            var bmp = new Bitmap(main.Width, main.Height);
            main.DrawToBitmap(bmp, new Rectangle(Point.Empty, main.Size));
            return bmp;
        }
    }
}
