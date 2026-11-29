using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace GUedang
{
    public partial class Kasir : UserControl
    {
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                roundedButton1.PerformClick();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
        public Kasir()
        {
            InitializeComponent();
            lblKasir1.Text = Sesi.NamaUser;

            UC_Kasir dashoardKasir = new UC_Kasir();
            dashoardKasir.Dock = DockStyle.Fill;
            dashoardKasir.NamaKasir = Sesi.NamaUser;

            panelKasirHalaman.Controls.Add(dashoardKasir);
        }

        // ================= HEADER TEMBUS KE BANNER =================
        // Label/ikon di atas gambar baru benar-benar tembus kalau menjadi "anak" dari
        // kontrol yang memegang gambar banner (bukan anak panel putih).
        private void TembusKeBanner(params Control[] daftar)
        {
            Control? banner = CariBanner(daftar);

            foreach (Control c in daftar)
            {
                if (c == null) continue;

                if (banner != null && c.Parent != banner)
                {
                    // simpan posisi di layar, pindahkan induknya, lalu kembalikan posisinya
                    Point posisi = banner.PointToClient(c.Parent!.PointToScreen(c.Location));
                    c.Parent = banner;
                    c.Location = posisi;
                    c.BringToFront();
                }
                c.BackColor = Color.Transparent;
            }
        }

        // cari kontrol di area header (tinggi <= 250, lebar >= 40%) yang punya gambar
        private Control? CariBanner(Control[] kecuali)
        {
            Control? terbaik = null;
            int areaTerbaik = 0;

            foreach (Control c in SemuaKontrol(this))
            {
                if (kecuali.Contains(c)) continue;

                bool punyaGambar = (c is PictureBox pb && pb.Image != null) || c.BackgroundImage != null;
                if (!punyaGambar) continue;
                if (c.Height > 250 || c.Width < Width * 0.4) continue;

                int area = c.Width * c.Height;
                if (area > areaTerbaik) { areaTerbaik = area; terbaik = c; }
            }
            return terbaik;
        }

        private static IEnumerable<Control> SemuaKontrol(Control induk)
        {
            foreach (Control c in induk.Controls)
            {
                yield return c;
                foreach (Control anak in SemuaKontrol(c))
                    yield return anak;
            }
        }

        private void panelKasirHalaman_Paint(object sender, PaintEventArgs e)
        {
        }

        private void BukaHalaman(UserControl halaman)
        {
            panelKasirHalaman.Controls.Clear();

            halaman.Dock = DockStyle.Fill;

            panelKasirHalaman.Controls.Add(halaman);
        }

        private void panel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void Kasir_Load(object sender, EventArgs e)
        {
            UC_Kasir halamanKasir = new UC_Kasir();
            halamanKasir.Dock = DockStyle.Fill;
            panelKasirHalaman.Controls.Clear();
            panelKasirHalaman.Controls.Add(halamanKasir);

            // nama kasir, "Selamat datang", dan ikon tembus ke gambar banner
            TembusKeBanner(lblKasir1, label2, pictureBox2);
        }

        private void roundedButton1_Click(object sender, EventArgs e)
        {
            DialogResult hasil = MessageBox.Show("Apakah Anda yakin ingin keluar?", "Konfirmasi", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (hasil == DialogResult.Yes)
            {
                LoginAkun DashboardLogin = new LoginAkun();
                DashboardLogin.Show();
                this.Hide();

            }
        }

        private void lblKasir_Click(object sender, EventArgs e)
        {

        }

        private void label7_Click(object sender, EventArgs e)
        {

        }

        private void roundedButton1_Click_2(object sender, EventArgs e)
        {
            DialogResult hasil = MessageBox.Show("Apakah Anda yakin ingin keluar?", "Konfirmasi", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (hasil == DialogResult.Yes)
            {
                Sesi.Logout();

                if (Session.UserAktif != null)
                {
                    AktivitasStore.Catat(
                        Session.UserAktif.Nama,
                        Session.UserAktif.Role.ToString(),
                        "Logout"
                    );
                }
                Form admin = this.FindForm();
                LoginAkun dashboardLogin = new LoginAkun();
                dashboardLogin.Show();

                if (admin != null)
                {
                    admin.Close();
                }

            }
        }

        private void lblKasir1_Click(object sender, EventArgs e)
        {

        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }

        private void panel1_Paint_1(object sender, PaintEventArgs e)
        {

        }
    }
}