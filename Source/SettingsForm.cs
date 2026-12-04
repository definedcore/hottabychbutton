using System;
using System.Drawing;
using System.Windows.Forms;

namespace HottabychInternet
{
    public class SettingsForm : Form
    {
        private TextBox connectionBox, shortcutBox;
        private RadioButton shortcutRadio, rasRadio, menuRadio;
        private NumericUpDown sizeBox;
        private TrackBar sizeSlider;
        private Action<int> sizeChanged;
        private bool syncingSize;
        private CheckBox startupBox;
        public string ConnectionName { get { return connectionBox.Text.Trim(); } }
        public string ShortcutPath { get { return shortcutBox.Text.Trim(); } }
        public int ButtonSize { get { return (int)sizeBox.Value; } }
        public bool StartAtStartup { get { return startupBox.Checked; } }
        public string ActionMode
        {
            get { return shortcutRadio.Checked ? "Shortcut" : (rasRadio.Checked ? "RasDial" : "Menu"); }
        }

        public SettingsForm(string connection, string mode, string shortcut, int buttonSize, bool startAtStartup, Action<int> onSizeChanged)
        {
            sizeChanged = onSizeChanged;
            Text = "Хоттабыч — Настройки";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(490, 420);
            Font = SystemFonts.MessageBoxFont;

            Label actionLabel = new Label(); actionLabel.Text = "Действие при нажатии:"; actionLabel.SetBounds(16, 12, 450, 22); Controls.Add(actionLabel);
            shortcutRadio = new RadioButton(); shortcutRadio.Text = "Запустить выбранный ярлык (рекомендуется)"; shortcutRadio.SetBounds(22, 38, 450, 24); shortcutRadio.Checked = mode == "Shortcut"; Controls.Add(shortcutRadio);
            rasRadio = new RadioButton(); rasRadio.Text = "Подключить / отключить PPPoE через rasdial"; rasRadio.SetBounds(22, 64, 450, 24); rasRadio.Checked = mode == "RasDial"; Controls.Add(rasRadio);
            menuRadio = new RadioButton(); menuRadio.Text = "Показывать меню выбора"; menuRadio.SetBounds(22, 90, 450, 24); menuRadio.Checked = mode == "Menu"; Controls.Add(menuRadio);

            Label shortcutLabel = new Label(); shortcutLabel.Text = "Путь к ярлыку (.lnk):"; shortcutLabel.SetBounds(16, 126, 450, 20); Controls.Add(shortcutLabel);
            shortcutBox = new TextBox(); shortcutBox.Text = shortcut; shortcutBox.SetBounds(18, 148, 355, 24); Controls.Add(shortcutBox);
            Button browse = new Button(); browse.Text = "Обзор…"; browse.SetBounds(380, 146, 90, 27); Controls.Add(browse);
            browse.Click += delegate { OpenFileDialog dlg = new OpenFileDialog(); dlg.Title = "Выберите ярлык для запуска"; dlg.Filter = "Ярлыки Windows (*.lnk)|*.lnk|Все файлы (*.*)|*.*"; dlg.CheckFileExists = true; if (dlg.ShowDialog(this) == DialogResult.OK) shortcutBox.Text = dlg.FileName; };

            Label connectionLabel = new Label(); connectionLabel.Text = "Имя PPPoE-подключения (для режима rasdial):"; connectionLabel.SetBounds(16, 187, 450, 20); Controls.Add(connectionLabel);
            connectionBox = new TextBox(); connectionBox.Text = connection; connectionBox.SetBounds(18, 209, 452, 24); Controls.Add(connectionBox);

            Label sizeLabel = new Label(); sizeLabel.Text = "Размер кнопки (64–480 пикселей):"; sizeLabel.SetBounds(16, 247, 300, 20); Controls.Add(sizeLabel);
            sizeBox = new NumericUpDown(); sizeBox.Minimum = 64; sizeBox.Maximum = 480; sizeBox.Increment = 1; sizeBox.Value = Math.Max(64, Math.Min(480, buttonSize)); sizeBox.SetBounds(18, 270, 100, 24); Controls.Add(sizeBox);
            sizeSlider = new TrackBar(); sizeSlider.Minimum = 64; sizeSlider.Maximum = 480; sizeSlider.TickFrequency = 32; sizeSlider.SmallChange = 1; sizeSlider.LargeChange = 16; sizeSlider.Value = (int)sizeBox.Value; sizeSlider.SetBounds(128, 262, 340, 45); Controls.Add(sizeSlider);
            sizeBox.ValueChanged += delegate
            {
                if (syncingSize) return;
                syncingSize = true; sizeSlider.Value = (int)sizeBox.Value; syncingSize = false;
                if (sizeChanged != null) sizeChanged((int)sizeBox.Value);
            };
            sizeSlider.ValueChanged += delegate
            {
                if (syncingSize) return;
                syncingSize = true; sizeBox.Value = sizeSlider.Value; syncingSize = false;
                if (sizeChanged != null) sizeChanged(sizeSlider.Value);
            };

            startupBox = new CheckBox(); startupBox.Text = "Запускать Хоттабыча при входе в Windows"; startupBox.Checked = startAtStartup; startupBox.SetBounds(18, 315, 450, 24); Controls.Add(startupBox);

            Button ok = new Button(); ok.Text = "OK"; ok.SetBounds(285, 370, 85, 28); ok.DialogResult = DialogResult.OK; Controls.Add(ok);
            Button cancel = new Button(); cancel.Text = "Отмена"; cancel.SetBounds(380, 370, 90, 28); cancel.DialogResult = DialogResult.Cancel; Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
        }
    }
}
