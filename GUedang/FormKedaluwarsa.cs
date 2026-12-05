namespace GUedang
{
    /// <summary>Meminta tanggal kedaluwarsa stok yang masuk (untuk barang yang bisa kedaluwarsa).</summary>
    public class FormKedaluwarsa : Form
    {
        private readonly DateTimePicker _tanggal;

        public DateTime Tanggal => _tanggal.Value.Date;

        public FormKedaluwarsa(string namaBarang)
        {
            Text = "Tanggal Kedaluwarsa";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(400, 170);
            Font = new Font("Segoe UI", 10F);
            BackColor = Color.White;

            var info = new Label
            {
                Text = $"\"{namaBarang}\" bisa kedaluwarsa.\nIsi tanggal kedaluwarsa stok yang masuk ini:",
                AutoSize = false,
                Location = new Point(20, 18),
                Size = new Size(360, 50)
            };

            _tanggal = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Location = new Point(20, 76),
                Width = 200,
                MinDate = DateTime.Today.AddDays(1),
                Value = DateTime.Today.AddMonths(6)
            };

            var simpan = new Button
            {
                Text = "Simpan",
                DialogResult = DialogResult.OK,
                Location = new Point(190, 120),
                Size = new Size(90, 32)
            };
            var batal = new Button
            {
                Text = "Batal",
                DialogResult = DialogResult.Cancel,
                Location = new Point(290, 120),
                Size = new Size(90, 32)
            };
            AcceptButton = simpan;
            CancelButton = batal;

            Controls.AddRange(new Control[] { info, _tanggal, simpan, batal });
        }

        /// <summary>Mengembalikan tanggal yang dipilih, atau null jika dibatalkan.</summary>
        public static DateTime? Tanya(IWin32Window? induk, string namaBarang)
        {
            using var f = new FormKedaluwarsa(namaBarang);
            return f.ShowDialog(induk) == DialogResult.OK ? f.Tanggal : null;
        }
    }
}