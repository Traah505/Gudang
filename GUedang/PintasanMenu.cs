using System.Reflection;

namespace GUedang
{
    /// <summary>
    /// Pintasan keyboard untuk menu samping: tekan 1, 2, 3, ... untuk membuka menu sesuai urutan.
    /// Dipasang sekali di halaman yang memegang sidebar. Menu dicari lewat tulisannya.
    /// </summary>
    public static class PintasanMenu
    {
        public static void Pasang(Control shell, bool hanyaDenganCtrl, params string[] menu)
        {
            bool terpasang = false;

            void Hubungkan()
            {
                if (terpasang) return;
                Form? induk = shell.FindForm();
                if (induk == null) return;
                terpasang = true;

                Form form = induk;
                form.KeyPreview = true;

                KeyEventHandler tangani = (s, e) =>
                {
                    if (Tangani(shell, form, e, hanyaDenganCtrl, menu))
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                    }
                };
                form.KeyDown += tangani;

                // petunjuk kecil saat mouse diarahkan ke menu
                var tip = new ToolTip();
                for (int i = 0; i < menu.Length && i < 9; i++)
                {
                    var c = CariMenu(shell, menu[i]);
                    if (c != null)
                        tip.SetToolTip(c, hanyaDenganCtrl
                            ? $"Pintasan: Ctrl + {i + 1}"
                            : $"Pintasan: tekan {i + 1}");
                }

                shell.Disposed += (s, e) =>
                {
                    form.KeyDown -= tangani;
                    tip.Dispose();
                };
            }

            if (shell.IsHandleCreated) Hubungkan();
            shell.HandleCreated += (s, e) => Hubungkan();
            shell.ParentChanged += (s, e) => Hubungkan();
        }

        private static bool Tangani(Control shell, Form form, KeyEventArgs e, bool hanyaCtrl, string[] menu)
        {
            if (e.Alt || e.Shift) return false;

            int nomor = Nomor(e.KeyCode);
            if (nomor < 1 || nomor > menu.Length) return false;

            if (hanyaCtrl && !e.Control) return false;
            if (!e.Control && SedangMengetik(form)) return false;   // jangan ganggu saat mengetik
            if (!shell.Visible) return false;

            var tujuan = CariMenu(shell, menu[nomor - 1]);
            if (tujuan == null) return false;

            Klik(tujuan);
            return true;
        }

        private static int Nomor(Keys k)
        {
            if (k >= Keys.D1 && k <= Keys.D9) return k - Keys.D0;
            if (k >= Keys.NumPad1 && k <= Keys.NumPad9) return k - Keys.NumPad0;
            return 0;
        }

        // true jika kursor sedang di kotak yang menerima ketikan
        private static bool SedangMengetik(Form form)
        {
            Control c = form;
            while (c is ContainerControl cc && cc.ActiveControl != null)
                c = cc.ActiveControl;

            return c is TextBoxBase
                || c is NumericUpDown
                || c is ComboBox
                || c is DateTimePicker
                || c.GetType().Name.Contains("TextBox", StringComparison.OrdinalIgnoreCase)
                || (c is DataGridView g && g.IsCurrentCellInEditMode);
        }

        // cari menu lewat tulisannya (tombol lebih diutamakan daripada label judul halaman)
        private static Control? CariMenu(Control root, string teks)
        {
            var cocok = SemuaKontrol(root)
                .Where(c => c.Visible && c.Enabled &&
                            c.Text.Trim().Equals(teks, StringComparison.OrdinalIgnoreCase))
                .ToList();
            return cocok.OfType<Button>().FirstOrDefault() ?? cocok.FirstOrDefault();
        }

        private static void Klik(Control c)
        {
            if (c is Button b) { b.PerformClick(); return; }

            typeof(Control)
                .GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)?
                .Invoke(c, new object[] { EventArgs.Empty });
        }

        private static IEnumerable<Control> SemuaKontrol(Control induk)
        {
            foreach (Control c in induk.Controls)
            {
                yield return c;
                foreach (var anak in SemuaKontrol(c))
                    yield return anak;
            }
        }
    }
}