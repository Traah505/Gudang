using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace GUedang
{
    public partial class UC_DashboardAdmin : UserControl
    {
        public UC_DashboardAdmin()
        {
            InitializeComponent();
          
        }

        private void roundedButtonDashboard_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonDashboard.BackColor = Color.DodgerBlue;
            UC_Dashboard halamanDashboard = new UC_Dashboard();
            TampilkanHalaman(halamanDashboard);
        }
        private void roundedButtonUser_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonUser.BackColor = Color.DodgerBlue;
        }
        private void roundedButtonBarang_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonBarang.BackColor = Color.DodgerBlue;
        }
        private void roundedButtonLaporan_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonLaporan.BackColor = Color.DodgerBlue;
        }
        private void roundedButtonRiwayat_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonRiwayat.BackColor = Color.DodgerBlue;
            UC_RiwayatGudang halamanRiwayat = new UC_RiwayatGudang();
            TampilkanHalaman(halamanRiwayat);

        }

        private void roundedButtonLaporanAktivitas_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonLaporanAktivitas.BackColor = Color.DodgerBlue;
            UC_LaporanAktivitas halamanAktivitas = new UC_LaporanAktivitas();
            TampilkanHalaman(halamanAktivitas);
        }
        private void ResetButtonColors()
        {
            roundedButtonDashboard.BackColor = Color.Navy;
            roundedButtonUser.BackColor = Color.Navy;
            roundedButtonLaporan.BackColor = Color.Navy;
            roundedButtonBarang.BackColor = Color.Navy;
            roundedButtonRiwayat.BackColor = Color.Navy;
            roundedButtonLaporanAktivitas.BackColor = Color.Navy;
            roundedButtonLaba.BackColor = Color.Navy;
        }

        private void TampilkanHalaman(UserControl Halaman)
        {
            panelContent2.Controls.Clear();
            Halaman.Dock = DockStyle.Fill;
            panelContent2.Controls.Add(Halaman);
        }

        private void roundedButtonUser_Click_2(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonUser.BackColor = Color.DodgerBlue;
            UC_User halamanUser = new UC_User();
            TampilkanHalaman(halamanUser);
        }
        private void roundedButtonRiwayat_Click_2(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonRiwayat.BackColor = Color.DodgerBlue;
            UC_RiwayatGudang halamanRiwayat = new UC_RiwayatGudang();
            TampilkanHalaman(halamanRiwayat);
        }

        private void roundedPanel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void lblJumlahUser_Click(object sender, EventArgs e)
        {

        }

        private void label5_Click(object sender, EventArgs e)
        {

        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;

            switch (key)
            {
                case Keys.F1:
                case Keys.NumPad1:
                    roundedButtonDashboard.PerformClick();
                    return true;

                case Keys.F2:
                case Keys.NumPad2:
                    roundedButtonUser.PerformClick();
                    return true;

                case Keys.F3:
                case Keys.NumPad3:
                    roundedButtonBarang.PerformClick();
                    return true;

                case Keys.F4:
                case Keys.NumPad4:
                    roundedButtonLaporan.PerformClick();
                    return true;

                case Keys.F5:
                case Keys.NumPad5:
                    roundedButtonRiwayat.PerformClick();
                    return true;

                case Keys.F6:
                case Keys.NumPad6:
                    roundedButtonLaporanAktivitas.PerformClick();
                    return true;

                case Keys.F7:
                case Keys.NumPad7:
                    roundedButtonLaba.PerformClick();
                    return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
        private void UC_DashboardAdmin_Load(object sender, EventArgs e)
        {
           
            // Kode lama kamu tetap di sini
        }
        private void pictureBox3_Click(object sender, EventArgs e)
        {

        }

        private void roundedButtonBarang_Click_1(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonBarang.BackColor = Color.DodgerBlue;
            UC_Barang halamanBarang = new UC_Barang();
            TampilkanHalaman(halamanBarang);
        }

        private void roundedButtonLaporan_Click_1(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonLaporan.BackColor = Color.DodgerBlue;
            UC_Laporan halamanLaporan = new UC_Laporan();
            TampilkanHalaman(halamanLaporan);
        }

        private void roundedButtonRiwayat_Click_1(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonRiwayat.BackColor = Color.DodgerBlue;
            UC_RiwayatGudang halamanRiwayat = new UC_RiwayatGudang();
            TampilkanHalaman(halamanRiwayat);
        }

        private void panelContent2_Paint(object sender, PaintEventArgs e)
        {

        }

        private void dgvRequestUser_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        

        private void roundedButtonLogoutKsir_Click(object sender, EventArgs e)
        {

        }

        private void roundedButtonLaporanGudang_Click(object sender, EventArgs e)
        {

        }

        private void roundedButtonLaba_Click(object sender, EventArgs e)
        {
            ResetButtonColors();
            roundedButtonLaba.BackColor = Color.DodgerBlue;
            UC_LaporanLaba halamanLaba = new UC_LaporanLaba();
            TampilkanHalaman(halamanLaba);
        }
    }
}
