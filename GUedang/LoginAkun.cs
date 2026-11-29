using System;
using System.Windows.Forms;

// Ganti isi LoginAkun.cs (di luar InitializeComponent) dengan kode ini.
// Nama control yang diasumsikan (ubah lewat Properties > (Name) kalau berbeda):
//   txtNama, txtPassword (RoundedTextBox), chkLihatPassword (CheckBox), btnLogin (Button)
namespace GUedang
{
    public partial class LoginAkun : Form
    {
        public LoginAkun()
        {
            InitializeComponent();

            // Enter pada Nama pindah ke Password
            txtNama.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    txtPassword.Focus();
                }
            };
            txtPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Space)
                {
                    e.SuppressKeyPress = true;
                    chkLihatPassword.Checked = !chkLihatPassword.Checked;
                }
            };
            // Enter pada Password menjalankan Login
            txtPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    btnLogin.PerformClick();
                }
            };

            // Esc menjalankan Exit
            this.KeyPreview = true;
            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    this.Close();
                }
            };


        }

        private void LoginAkun_Load(object sender, EventArgs e)
        {
            btnLogin.Click += btnLogin_Click;
            chkLihatPassword.CheckedChanged += chkLihatPassword_CheckedChanged_1
                ;

         
            txtPassword.UseSystemPasswordChar = true;
        }

        private void BukaDashboard(UserAkun user)
        {
            UserControl dashboard;

            switch (user.Role)
            {
                case Roles.Admin: dashboard = new Admin(user.Nama); break;
                case Roles.Kasir:
                    dashboard = new Kasir();
                    break;
                case Roles.Gudang: dashboard = new Gudang(); break;
                default:
                    MessageBox.Show("Role \"" + user.Role + "\" tidak dikenali.", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
            }


            using (var host = new Form())
            {
                host.Text = "SMK Mart - " + user.Role + " (" + user.Nama + ")";
                host.StartPosition = FormStartPosition.CenterScreen;
                host.ClientSize = dashboard.Size;
                dashboard.Dock = DockStyle.Fill;
                host.Controls.Add(dashboard);

                Hide();
                host.ShowDialog();
            }

            Session.UserAktif = null;
            txtNama.Text = "";
            txtPassword.Text = "";
            chkLihatPassword.Checked = false;
            Show();
            txtNama.Focus();
        }

        private void chkLihatPassword_CheckedChanged_1(object sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar = !chkLihatPassword.Checked;
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            string nama = txtNama.Text.Trim();
            string password = txtPassword.Text;

            if (nama.Length == 0 || password.Length == 0)
            {
                MessageBox.Show("Nama dan password harus diisi.", "Login",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            UserAkun user;
            string pesan;
            try
            {
                user = UserStore.Login(nama, password, out pesan);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Gagal membaca data user:\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (user == null)
            {
                {
                    AktivitasStore.Catat(
                        nama,
                        "Tidak diketahui",
                        "Percobaan login gagal: " + pesan
                    );

                    MessageBox.Show(pesan, "Login gagal",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);

                    txtPassword.Text = "";
                    txtPassword.Focus();
                    return;
                }
            }

            Session.UserAktif = user;
            Sesi.NamaUser = user.Nama;
            Sesi.RoleUser = user.Role;

            AktivitasStore.Catat(user.Nama, user.Role.ToString(), "Login");
            BukaDashboard(user);

        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void pnlRight_Paint(object sender, PaintEventArgs e)
        {

        }

        private void picLogo_Click(object sender, EventArgs e)
        {

        }

        private void chkLihatPassword_CheckedChanged(object sender, EventArgs e)
        {

        }
    }
}

        