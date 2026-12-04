// ============================================================================
//  UC_KRNJGBLNJKasir  —  Halaman "Keranjang Belanja" milik Kasir
//
//  Alur singkat:
//   1. Kasir mencari barang (ketik/scan kode, atau ketik nama, atau pilih kategori).
//   2. Barang ditambahkan ke keranjang (_keranjang) bersama jumlahnya.
//   3. Total dihitung otomatis (lapisan stok FIFO, diskon, metode bayar).
//   4. Kasir menekan Bayar -> transaksi disimpan, stok berkurang, log dicatat, struk tampil.
//
//  Semua komentar di file ini hanya penjelasan; tidak ada kode yang diubah.
// ============================================================================

// Dipakai untuk atribut [Browsable] dan [DesignerSerializationVisibility] di bawah
// serta LicenseManager (mendeteksi mode desain).
using System.ComponentModel;

// Dipakai untuk CultureInfo ("id-ID") dan NumberStyles saat membaca persen diskon.
using System.Globalization;

namespace GUedang
{
    // "partial" artinya class ini dipecah di dua file:
    //   - UC_KRNJGBLNJKasir.cs          (file ini: logika)
    //   - UC_KRNJGBLNJKasir.Designer.cs (tampilan: tombol, tabel, label, dll.)
    // Keduanya digabung oleh compiler menjadi satu class.
    public partial class UC_KRNJGBLNJKasir : UserControl
    {
        // ================= DATA KERANJANG =================

        // Satu baris isi keranjang. Sengaja hanya menyimpan kode, nama, dan jumlah.
        // Harga TIDAK disimpan di sini karena harga bisa berbeda per lapisan stok
        // (barang yang dibeli gudang pada waktu berbeda bisa punya harga jual berbeda),
        // jadi harga dihitung ulang setiap kali lewat BagiHarga().
        private class ItemKeranjang
        {
            public string Kode = "";   // kode barang, mis. BRG-001
            public string Nama = "";   // nama barang (untuk ditampilkan & dicatat di struk)
            public int Qty;            // jumlah yang dibeli
        }

        // Format angka Indonesia: 1.000.000 (titik sebagai pemisah ribuan).
        private readonly CultureInfo _id = new("id-ID");

        // Daftar semua barang yang sedang ada di keranjang.
        private readonly List<ItemKeranjang> _keranjang = new();

        // Pengingat (tooltip) kecil yang muncul saat kursor diarahkan ke tombol, mis. "Bayar (F12)".
        private readonly ToolTip _tipPintasan = new();

        // Penanda: true saat kode sedang mengisi combo kategori secara otomatis.
        // Dipakai supaya perubahan combo yang dilakukan program tidak memicu pencarian berulang.
        private bool _loading;

        // Penanda: true saat kode sedang mengisi kotak Diskon/Uang diterima secara otomatis.
        // Dipakai supaya perubahan teks dari program tidak memicu Hitung() berulang-ulang.
        private bool _updating;

        /// <summary>Isi dari user yang login, mis. new UC_KRNJGBLNJKasir { NamaKasir = user.Username }</summary>
        // [Browsable(false)]  -> properti ini disembunyikan dari jendela Properties di designer.
        // [DesignerSerializationVisibility(Hidden)] -> designer tidak menulis nilainya ke file .Designer.cs.
        // Tujuannya mencegah error/kekacauan di designer karena nilainya hanya diisi saat program berjalan.
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string NamaKasir { get; set; } = "kasir";

        // ================= CONSTRUCTOR =================
        public UC_KRNJGBLNJKasir()
        {
            // Membuat semua kontrol yang digambar di designer (tombol, tabel, dsb.).
            InitializeComponent();

            // Semua pengaturan awal dilakukan di event Load (lihat UC_Kasir_Load),
            // bukan di sini, supaya tidak jalan di mode desain Visual Studio.
            Load += UC_Kasir_Load;

            // Berlangganan "kabar" dari BarangStore: setiap data barang berubah
            // (stok bertambah/berkurang, barang baru, dll.) halaman ini ikut menyegarkan daftar barangnya.
            BarangStore.DataChanged += OnDataChanged;

            // Saat halaman ditutup, berhenti berlangganan supaya tidak ada kebocoran memori
            // dan tidak memanggil halaman yang sudah tidak ada.
            Disposed += (s, e) => BarangStore.DataChanged -= OnDataChanged;
        }

        // Dipanggil BarangStore ketika data barang berubah.
        private void OnDataChanged()
        {
            // Event bisa datang dari thread lain. BeginInvoke memastikan MuatProduk
            // dijalankan di thread tampilan (UI) agar aman dan tidak error.
            // Pengecekan IsHandleCreated/IsDisposed mencegah error kalau halaman sudah ditutup.
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(MuatProduk));
        }

        // ================= PENGATURAN AWAL (SAAT HALAMAN DIMUAT) =================
        private void UC_Kasir_Load(object? sender, EventArgs e)
        {
            // Event Load juga ikut jalan ketika halaman dibuka di designer Visual Studio.
            // Di situ BarangStore, file JSON, dll. belum siap, jadi langsung keluar.
            if (DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;

            // ---- pengaturan tabel ----
            // Kedua tabel hanya untuk dilihat (ReadOnly), pilihannya per baris penuh,
            // dan tinggi barisnya tidak boleh diubah-ubah pengguna.
            foreach (var g in new[] { dgvProduk, dgvKeranjang })
            {
                g.ReadOnly = true;
                g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                g.AllowUserToResizeRows = false;
            }

            // Kolom angka (No, Harga, Stok, Jumlah, Subtotal) diratakan ke kanan supaya rapi.
            foreach (var c in new[] { colNo, colHarga, colStok, colKQty, colKHarga, colKSubtotal })
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            // Metode bayar awal = item pertama di daftar ("Tunai").
            cmbMetode.SelectedIndex = 0;

            // ---- pencarian barang ----
            // Setiap kali teks di kolom Kode atau Nama berubah, daftar barang langsung disaring ulang.
            txtKode.TextChanged += (s, ev) => MuatProduk();
            txtNama.TextChanged += (s, ev) => MuatProduk();

            // Mengganti kategori juga menyaring ulang, kecuali saat combo sedang diisi otomatis (_loading).
            cmbKategori.SelectedIndexChanged += (s, ev) => { if (!_loading) MuatProduk(); };

            // Enter di kolom Kode = cari kode persis lalu tambahkan (cocok untuk scanner barcode).
            txtKode.KeyDown += txtKode_KeyDown;

            // ---- menambah ke keranjang ----
            // Tombol "+" di sebelah Jumlah menambahkan barang yang sedang dipilih di daftar.
            btnTambah.Click += (s, ev) => TambahDariDaftar();

            // Klik dua kali pada baris barang juga menambahkannya (RowIndex >= 0 = bukan klik di judul kolom).
            dgvProduk.CellDoubleClick += (s, ev) => { if (ev.RowIndex >= 0) TambahDariDaftar(); };

            // ---- mengubah isi keranjang ----
            btnTambahQty.Click += (s, ev) => UbahQty(+1);   // tombol "+" : jumlah item terpilih naik 1
            btnKurang.Click += (s, ev) => UbahQty(-1);      // tombol "-" : jumlah item terpilih turun 1
            btnHapusItem.Click += (s, ev) => HapusItem();   // hapus item terpilih dari keranjang

            // Tombol Batal: kosongkan keranjang (true = tanya konfirmasi dulu).
            btnBatal.Click += (s, ev) => Kosongkan(true);

            // ---- pembayaran ----
            // Setiap kali diskon atau metode berubah, total & kembalian dihitung ulang.
            txtDiskon.TextChanged += (s, ev) => Hitung();
            cmbMetode.SelectedIndexChanged += (s, ev) => Hitung();

            // Uang diterima: hitung ulang kembalian saat diketik, kecuali saat teksnya diubah oleh program (_updating).
            txtBayar.TextChanged += (s, ev) => { if (!_updating) Hitung(); };

            // Uang diterima hanya boleh berisi angka (lihat HanyaAngka di bawah).
            txtBayar.KeyPress += HanyaAngka;

            // Saat kursor meninggalkan kolom, angka dirapikan jadi 100.000 (lihat FormatBayar).
            txtBayar.Leave += (s, ev) => FormatBayar();

            // Enter di kolom Uang diterima = langsung Bayar.
            // SuppressKeyPress mencegah bunyi "ding" bawaan Windows saat menekan Enter.
            txtBayar.KeyDown += (s, ev) =>
            {
                if (ev.KeyCode == Keys.Enter) { ev.SuppressKeyPress = true; Bayar(); }
            };
            btnBayar.Click += (s, ev) => Bayar();

            // Memasang tooltip, label petunjuk pintasan, dan fokus otomatis (lihat PasangPintasan).
            PasangPintasan();

            // Isi daftar barang & keranjang untuk pertama kali, lalu arahkan kursor ke kolom Kode.
            MuatProduk();
            RefreshKeranjang();
            txtKode.Focus();
        }

        // ================= HARGA PER LAPISAN (FIFO) =================
        // FIFO = First In First Out: stok yang masuk lebih dulu dijual lebih dulu.
        // Jumlah di keranjang dibagi ke lapisan stok: stok lama dijual dulu.
        // Lapisan yang harga jualnya sama digabung jadi satu baris.
        //
        // Contoh: beli 12 pcs, stok lama sisa 10 @ Rp1.000 dan stok baru @ Rp1.200
        //         -> hasilnya dua baris: (10, 1.000) dan (2, 1.200).
        private static List<(int Qty, decimal Harga)> BagiHarga(ItemKeranjang x)
        {
            // HitungFifo meminta LapisanStokStore membagi x.Qty ke lapisan-lapisan stok.
            return LapisanStokStore.HitungFifo(x.Kode, x.Qty)
                .GroupBy(a => a.HargaJual)                                   // gabungkan lapisan yang harga jualnya sama
                .Select(g => (Qty: g.Sum(a => a.Qty), Harga: g.Key))         // jumlahkan Qty tiap kelompok harga
                .ToList();
        }

        // ================= DAFTAR BARANG =================
        // Mengisi tabel "Daftar Barang" sesuai kolom pencarian dan kategori yang aktif.
        private void MuatProduk()
        {
            // Sedang mengisi combo secara otomatis -> jangan dobel proses.
            if (_loading) return;

            // hanya barang yang stoknya sudah diisi gudang (stok > 0)
            // GetAll() mengembalikan salinan data, jadi aman diutak-atik.
            var semua = BarangStore.GetAll().Where(b => b.Stok > 0).ToList();

            // ---- isi combo kategori (hanya jika daftar kategori berubah) ----
            // 1) kumpulkan kategori unik dari barang yang tersedia, urut abjad.
            var kats = semua.Select(b => b.Kategori)
                            .Where(k => !string.IsNullOrWhiteSpace(k))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(k => k).ToList();

            // 2) ambil isi combo saat ini (Skip(1) = lewati item pertama "Semua").
            var sekarang = cmbKategori.Items.Cast<object>().Skip(1).Select(x => x.ToString()).ToList();

            // 3) hanya kalau berbeda, combo diisi ulang (menghindari kedip & hilangnya pilihan).
            if (!kats.SequenceEqual(sekarang))
            {
                // Ingat kategori yang sedang dipilih supaya bisa dipilih lagi setelah diisi ulang.
                string pilih = cmbKategori.SelectedItem?.ToString() ?? "Semua";
                _loading = true;                       // cegah event SelectedIndexChanged memanggil MuatProduk lagi
                cmbKategori.Items.Clear();
                cmbKategori.Items.Add("Semua");        // item pertama: tampilkan semua kategori
                cmbKategori.Items.AddRange(kats.Cast<object>().ToArray());
                int idx = cmbKategori.Items.IndexOf(pilih);
                cmbKategori.SelectedIndex = idx >= 0 ? idx : 0;   // pilihan lama kalau masih ada, kalau tidak "Semua"
                _loading = false;
            }
            else if (cmbKategori.SelectedIndex < 0 && cmbKategori.Items.Count > 0)
            {
                // Daftar sama tapi belum ada pilihan -> pilih "Semua".
                _loading = true; cmbKategori.SelectedIndex = 0; _loading = false;
            }

            // ---- ambil kata kunci pencarian ----
            string kode = txtKode.Text.Trim();
            string nama = txtNama.Text.Trim();
            string kat = cmbKategori.SelectedItem?.ToString() ?? "Semua";

            // ---- saring barang ----
            // Kolom kosong = tidak menyaring. Contains(...) dengan IgnoreCase = cocok sebagian tanpa peduli huruf besar/kecil.
            var tampil = semua.Where(b =>
                    (kode.Length == 0 || b.Kode.Contains(kode, StringComparison.OrdinalIgnoreCase)) &&
                    (nama.Length == 0 || b.Nama.Contains(nama, StringComparison.OrdinalIgnoreCase)) &&
                    (kat == "Semua" || b.Kategori.Equals(kat, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(b => b.Nama).ToList();

            // ---- tampilkan ke tabel ----
            dgvProduk.Rows.Clear();
            int no = 1;
            foreach (var b in tampil)
            {
                // harga yang tampil = harga lapisan yang sedang dijual (FIFO)
                decimal hargaAktif = LapisanStokStore.HargaJualAktif(b.Kode);
                int i = dgvProduk.Rows.Add(no++, b.Kode, b.Nama,
                    hargaAktif.ToString("N0", _id), b.Kategori, b.Stok);

                // Tag = "label tersembunyi" di baris: menyimpan objek Barang aslinya,
                // sehingga saat baris dipilih kita tahu persis barang yang mana (lihat TambahDariDaftar).
                dgvProduk.Rows[i].Tag = b;
            }

            dgvProduk.ClearSelection();   // hilangkan sorotan baris otomatis dari DataGridView

            // saat mencari, baris pertama langsung terpilih supaya tinggal klik "+"
            if ((kode.Length > 0 || nama.Length > 0) && dgvProduk.Rows.Count > 0)
                dgvProduk.Rows[0].Selected = true;
        }

        // Dijalankan saat menekan tombol di kolom Kode. Hanya Enter yang diproses.
        private void txtKode_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;

            // Matikan perilaku bawaan Enter (bunyi "ding" dan lompat fokus).
            e.SuppressKeyPress = true;
            e.Handled = true;

            string kode = txtKode.Text.Trim();
            if (kode.Length == 0) return;   // kolom kosong -> tidak berbuat apa-apa

            var b = BarangStore.GetByKode(kode);   // pas dengan hasil scan barcode
            if (b == null)
            {
                MessageBox.Show($"Barang dengan kode \"{kode}\" tidak ditemukan.", "Tidak ditemukan",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtKode.SelectAll();   // blok semua teks supaya mudah diketik ulang
                return;
            }

            // Tambah ke keranjang sebanyak angka di kolom Jumlah.
            // Kalau berhasil, kosongkan kolom kode agar siap untuk barang berikutnya.
            if (Tambah(b, (int)nudJumlah.Value))
                txtKode.Clear();
            txtKode.Focus();
        }

        // Menambahkan barang yang sedang dipilih (disorot) di tabel Daftar Barang.
        private void TambahDariDaftar()
        {
            // Tidak ada baris terpilih, atau Tag-nya bukan objek Barang -> beri petunjuk.
            // "is not Barang b" sekaligus mengambil objek Barang ke variabel b.
            if (dgvProduk.SelectedRows.Count == 0 || dgvProduk.SelectedRows[0].Tag is not Barang b)
            {
                MessageBox.Show("Pilih barang dari daftar, atau ketik/scan kodenya lalu tekan Enter.",
                    "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Tambah(b, (int)nudJumlah.Value);
        }

        // ================= KERANJANG =================
        // Memasukkan barang ke keranjang. Mengembalikan true kalau berhasil, false kalau ditolak.
        private bool Tambah(Barang b, int qty)
        {
            // Ambil data barang terbaru dari store karena stok bisa sudah berubah
            // sejak tabel terakhir dimuat (mis. kasir lain menjual barang yang sama).
            var terbaru = BarangStore.GetByKode(b.Kode);   // stok paling baru
            if (terbaru == null)
            {
                MessageBox.Show("Barang ini sudah dihapus dari data.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                MuatProduk();
                return false;
            }

            // Cek apakah barang ini sudah ada di keranjang, dan berapa jumlahnya.
            var item = _keranjang.FirstOrDefault(x => x.Kode.Equals(terbaru.Kode, StringComparison.OrdinalIgnoreCase));
            int sudah = item?.Qty ?? 0;

            // Validasi 1: stok habis.
            if (terbaru.Stok <= 0)
            {
                MessageBox.Show($"Stok {terbaru.Nama} habis.", "Stok habis",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            // Validasi 2: jumlah yang sudah ada di keranjang + yang mau ditambah tidak boleh melebihi stok.
            if (sudah + qty > terbaru.Stok)
            {
                MessageBox.Show($"Stok {terbaru.Nama} tidak cukup.\nSisa stok: {terbaru.Stok}, di keranjang: {sudah}.",
                    "Stok tidak cukup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (item == null)
                // Barang belum ada di keranjang -> buat baris baru.
                _keranjang.Add(new ItemKeranjang
                {
                    Kode = terbaru.Kode,
                    Nama = terbaru.Nama,
                    Qty = qty
                });
            else
                // Sudah ada -> cukup tambah jumlahnya.
                item.Qty += qty;

            nudJumlah.Value = 1;                  // kembalikan kolom Jumlah ke 1
            RefreshKeranjang(terbaru.Kode);       // gambar ulang tabel & sorot barang yang baru ditambah
            return true;
        }

        // Mengambil item keranjang yang sedang disorot di tabel Keranjang (atau null kalau tidak ada).
        private ItemKeranjang? ItemTerpilih()
        {
            if (dgvKeranjang.SelectedRows.Count == 0) return null;
            return dgvKeranjang.SelectedRows[0].Tag as ItemKeranjang;
        }

        // Menambah (+1) atau mengurangi (-1) jumlah item yang dipilih di keranjang.
        private void UbahQty(int delta)
        {
            var item = ItemTerpilih();
            if (item == null)
            {
                MessageBox.Show("Pilih item di keranjang terlebih dahulu.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Menambah jumlah harus dicek lagi terhadap stok terbaru.
            if (delta > 0)
            {
                var b = BarangStore.GetByKode(item.Kode);
                if (b == null || item.Qty + delta > b.Stok)
                {
                    MessageBox.Show($"Stok {item.Nama} tidak cukup (sisa {b?.Stok ?? 0}).", "Stok tidak cukup",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            item.Qty += delta;
            if (item.Qty <= 0)
            {
                // Jumlah jadi 0 -> item otomatis dibuang dari keranjang.
                _keranjang.Remove(item);
                RefreshKeranjang();
            }
            else RefreshKeranjang(item.Kode);   // tetap sorot item yang sama setelah tabel digambar ulang
        }

        // Menghapus item yang dipilih dari keranjang (tanpa konfirmasi).
        private void HapusItem()
        {
            var item = ItemTerpilih();
            if (item == null)
            {
                MessageBox.Show("Pilih item di keranjang terlebih dahulu.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _keranjang.Remove(item);
            RefreshKeranjang();
        }

        // Mengosongkan keranjang & semua isian pembayaran.
        // konfirmasi = true  -> dipakai tombol Batal (tanya dulu & catat ke log).
        // konfirmasi = false -> dipakai setelah pembayaran sukses (langsung bersihkan).
        private void Kosongkan(bool konfirmasi)
        {
            // Apakah ada sesuatu yang perlu dibatalkan?
            bool adaIsi = _keranjang.Count > 0 || txtDiskon.Text.Length > 0 || txtBayar.Text.Length > 0;

            // Tanya "Yakin?" hanya kalau memang ada isinya; jawab selain Yes = batal membatalkan.
            if (konfirmasi && adaIsi &&
                MessageBox.Show("Kosongkan keranjang dan batalkan transaksi ini?", "Konfirmasi",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            // LOG TRANSAKSI DIBATALKAN
            // Dicatat hanya bila kasir sengaja membatalkan dan keranjang tidak kosong.
            if (konfirmasi && _keranjang.Count > 0)
            {
                int jumlahBarang = _keranjang.Sum(x => x.Qty);

                AktivitasStore.Catat(
                    Session.UserAktif.Nama,
                    "Kasir",
                    $"Transaksi dibatalkan sebelum pembayaran | Jumlah barang: {jumlahBarang}"
                );
            }

            _keranjang.Clear();

            // Kosongkan diskon & uang diterima tanpa memicu Hitung() berulang-ulang.
            _updating = true;
            txtDiskon.Clear();
            txtBayar.Clear();
            _updating = false;

            cmbMetode.SelectedIndex = 0;   // kembali ke Tunai
            nudJumlah.Value = 1;
            RefreshKeranjang();            // gambar ulang tabel kosong & reset total
            txtKode.Focus();               // siap untuk pelanggan berikutnya
        }

        // Menggambar ulang tabel Keranjang dari isi _keranjang, lalu menghitung ulang total.
        // pilihKode = kode barang yang ingin disorot setelah tabel digambar ulang.
        private void RefreshKeranjang(string? pilihKode = null)
        {
            // Kalau tidak diminta khusus, pertahankan item yang tadinya sedang disorot.
            pilihKode ??= ItemTerpilih()?.Kode;

            dgvKeranjang.Rows.Clear();
            int barisPilih = -1;
            foreach (var x in _keranjang)
            {
                // satu barang bisa tampil di beberapa baris kalau harganya berbeda (FIFO)
                foreach (var (qty, harga) in BagiHarga(x))
                {
                    int i = dgvKeranjang.Rows.Add(x.Kode, x.Nama, qty,
                        harga.ToString("N0", _id), (qty * harga).ToString("N0", _id));

                    // Tag menyimpan item aslinya, agar baris ini bisa dikenali saat dipilih.
                    dgvKeranjang.Rows[i].Tag = x;

                    // catat baris pertama milik barang yang ingin disorot
                    if (barisPilih < 0 && x.Kode == pilihKode) barisPilih = i;
                }
            }

            dgvKeranjang.ClearSelection();
            if (barisPilih >= 0) dgvKeranjang.Rows[barisPilih].Selected = true;

            Hitung();   // perbarui subtotal, total, dan kembalian
        }

        // ================= HITUNG & BAYAR =================

        // Versi 1: menghitung angka-angkanya saja dan mengembalikannya lewat parameter "out".
        // Dipakai oleh Hitung() (menampilkan) maupun Bayar() (menyimpan transaksi).
        private void Hitung(out decimal subtotal, out decimal diskon, out decimal total)
        {
            // Subtotal = jumlah (qty x harga) seluruh baris, memakai harga FIFO per lapisan.
            subtotal = _keranjang.Sum(x => BagiHarga(x).Sum(p => p.Qty * p.Harga));
            diskon = HitungDiskon(subtotal);
            total = subtotal - diskon;
        }

        // Versi 2: menghitung lalu MENAMPILKAN subtotal, total, dan kembalian ke layar.
        private void Hitung()
        {
            Hitung(out decimal subtotal, out decimal diskon, out decimal total);

            lblSubtotalNilai.Text = Rp(subtotal);
            lblTotalNilai.Text = Rp(total);

            // non-tunai: uang diterima otomatis = total
            // Untuk Transfer, kasir tidak perlu mengetik; kolom dikunci (ReadOnly) & diisi otomatis.
            bool tunai = (cmbMetode.SelectedItem?.ToString() ?? "Tunai") == "Tunai";
            txtBayar.ReadOnly = !tunai;
            if (!tunai)
            {
                _updating = true;   // jangan picu Hitung() lagi dari perubahan teks ini
                txtBayar.Text = total > 0 ? total.ToString("N0", _id) : "";
                _updating = false;
            }

            decimal bayar = ParseRupiah(txtBayar.Text);   // ubah teks "100.000" jadi angka 100000
            decimal kembali = bayar - total;

            if (total <= 0 || bayar == 0)
            {
                // Belum ada belanjaan / belum ada uang masuk -> tampilkan Rp 0 (hijau).
                lblKembaliJudul.Text = "Kembalian";
                lblKembaliNilai.Text = "Rp 0";
                lblKembaliNilai.ForeColor = Color.FromArgb(40, 140, 90);
            }
            else if (kembali >= 0)
            {
                // Uang cukup -> tampilkan kembalian (hijau).
                lblKembaliJudul.Text = "Kembalian";
                lblKembaliNilai.Text = Rp(kembali);
                lblKembaliNilai.ForeColor = Color.FromArgb(40, 140, 90);
            }
            else
            {
                // Uang kurang -> judul berubah jadi "Kurang" dan angkanya merah.
                lblKembaliJudul.Text = "Kurang";
                lblKembaliNilai.Text = Rp(-kembali);
                lblKembaliNilai.ForeColor = Color.FromArgb(210, 50, 50);
            }
        }

        /// <summary>Diskon: "5000" (rupiah) atau "10%" (persen).</summary>
        private decimal HitungDiskon(decimal subtotal)
        {
            string t = txtDiskon.Text.Trim();
            if (t.Length == 0 || subtotal <= 0) return 0;   // tidak ada diskon / keranjang kosong

            decimal diskon;
            if (t.EndsWith('%'))
            {
                // Bentuk persen, mis. "10%". Ambil angkanya, ganti koma jadi titik
                // agar "7,5%" dan "7.5%" sama-sama terbaca.
                string angka = t.TrimEnd('%').Trim().Replace(',', '.');
                if (!decimal.TryParse(angka, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal persen))
                    return 0;   // bukan angka yang valid -> abaikan diskon

                persen = Math.Clamp(persen, 0, 100);                    // batasi 0-100%
                diskon = Math.Round(subtotal * persen / 100m, 0);       // hitung nominal, dibulatkan ke rupiah
            }
            else
            {
                // Bentuk rupiah, mis. "5000" atau "5.000".
                diskon = ParseRupiah(t);
            }

            // Diskon tidak boleh negatif dan tidak boleh melebihi subtotal (total tidak boleh minus).
            return Math.Clamp(diskon, 0, subtotal);
        }

        // Memproses pembayaran: validasi -> buat transaksi -> simpan -> catat log -> tampilkan struk.
        private void Bayar()
        {
            // 1) Keranjang tidak boleh kosong.
            if (_keranjang.Count == 0)
            {
                MessageBox.Show("Keranjang masih kosong.", "Info",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 2) Hitung angka final.
            Hitung(out decimal subtotal, out decimal diskon, out decimal total);
            string metode = cmbMetode.SelectedItem?.ToString() ?? "Tunai";

            // Tunai: uang dari kolom yang diketik kasir. Non-tunai: dianggap pas sebesar total.
            decimal bayar = metode == "Tunai" ? ParseRupiah(txtBayar.Text) : total;

            // 3) Validasi total & uang diterima.
            if (total <= 0)
            {
                MessageBox.Show("Total belanja tidak boleh 0.", "Validasi",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (bayar < total)
            {
                MessageBox.Show($"Uang diterima kurang {Rp(total - bayar)}.", "Pembayaran kurang",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtBayar.Focus();   // arahkan kursor supaya kasir langsung memperbaiki
                return;
            }

            // 4) Susun objek transaksi yang akan disimpan.
            var trx = new Transaksi
            {
                Kode = TransaksiStore.BuatKode(),     // nomor transaksi unik, mis. TRX-20261128-001
                Tanggal = DateTime.Now,
                Kasir = Session.UserAktif.Nama,       // kasir yang sedang login
                Diskon = diskon,
                Metode = metode,
                Bayar = bayar,
                Kembali = bayar - total,
                // satu baris detail per lapisan stok (harga jual & harga beli sesuai lapisannya)
                // Harga beli ikut disimpan agar Laporan Laba bisa menghitung untung per lapisan.
                Detail = _keranjang.SelectMany(x =>
                    LapisanStokStore.HitungFifo(x.Kode, x.Qty).Select(a => new DetailTransaksi
                    {
                        KodeBarang = x.Kode,
                        NamaBarang = x.Nama,
                        Harga = a.HargaJual,
                        HargaBeli = a.HargaBeli,
                        Qty = a.Qty
                    })).ToList()
            };

            // 5) Simpan.
            // cek stok + kurangi stok + simpan, semua dilakukan oleh store
            // Kalau gagal (mis. stok ternyata sudah habis dibeli kasir lain), "error" berisi alasannya.
            if (!TransaksiStore.Simpan(trx, out string error))
            {
                // Catat kegagalan ke log aktivitas.
                AktivitasStore.Catat(
                    Session.UserAktif.Nama,
                    "Kasir",
                    $"Gagal transaksi | {trx.Kode} | {error}"
                );

                MessageBox.Show(error, "Transaksi gagal",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);

                MuatProduk();   // segarkan daftar karena stok mungkin sudah berubah
                return;
            }

            // LOG TRANSAKSI BERHASIL
            int jumlahBarang = trx.Detail.Sum(x => x.Qty);

            AktivitasStore.Catat(
                Session.UserAktif.Nama,
                "Kasir",
                $"Transaksi berhasil | {trx.Kode} | Total: {Rp(total)} | Jumlah barang: {jumlahBarang}"
            );

            // LOG PEMBAYARAN
            AktivitasStore.Catat(
                Session.UserAktif.Nama,
                "Kasir",
                $"Pembayaran berhasil | {trx.Kode} | Metode: {metode} | Bayar: {Rp(bayar)} | Kembalian: {Rp(bayar - total)}"
            );

            // 6) Bersihkan halaman untuk pelanggan berikutnya (false = tanpa konfirmasi & tanpa log batal).
            Kosongkan(false);
            MuatProduk();   // stok barang sudah berkurang -> segarkan daftar

            // tampilkan struk
            StrukHelper.Tampilkan(FindForm(), trx);

            // DIMATIKAN: kasir tetap di halaman Keranjang belanja setelah struk ditutup.
            // TransaksiSelesai?.Invoke(trx);
        }

        // ================= HELPER =================

        // Mengubah angka jadi teks rupiah: 15000 -> "Rp 15.000".
        private string Rp(decimal nilai) => "Rp " + nilai.ToString("N0", _id);

        // Mengubah teks apa pun jadi angka dengan hanya mengambil digitnya:
        // "Rp 15.000" -> 15000, "10,5" -> 105, "abc" -> 0.
        private static decimal ParseRupiah(string teks)
        {
            string digit = new string(teks.Where(char.IsDigit).ToArray());
            return decimal.TryParse(digit, out var v) ? v : 0;
        }

        // Merapikan isi kolom Uang diterima menjadi berformat ribuan: "100000" -> "100.000".
        private void FormatBayar()
        {
            if (txtBayar.ReadOnly) return;   // non-tunai: isinya diatur otomatis, jangan diubah
            decimal v = ParseRupiah(txtBayar.Text);
            _updating = true;                // perubahan dari program, jangan picu Hitung() ganda
            txtBayar.Text = v > 0 ? v.ToString("N0", _id) : "";
            _updating = false;
        }

        // Dipasang di event KeyPress kolom Uang diterima: menolak semua tombol selain angka.
        // Tombol kontrol (Backspace, Ctrl+V, dll.) tetap diizinkan.
        private static void HanyaAngka(object? sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;   // Handled = true artinya "karakter ini diabaikan"
        }

        // ================= PINTASAN KEYBOARD =================
        // F1-F4 dipakai form utama untuk ganti halaman, jadi JANGAN dipakai di sini.
        //
        //  F5 Kode        F6 Nama       F7 Jumlah     F8 Tabel keranjang   F9 Uang diterima
        //  F11 Uang pas   F12 Bayar     Ctrl+Enter Bayar
        //  Ctrl+D Diskon  Ctrl+M Ganti metode   Ctrl+B Batal   Esc Kosongkan kolom pencarian
        //  Enter: di Nama/Jumlah/daftar barang = tambah ke keranjang; di Diskon/Metode = lanjut ke Uang diterima
        //         (Enter di Kode dan di Uang diterima sudah ditangani handler KeyDown di atas)
        //  Panah atas/bawah di Kode/Nama = geser pilihan di Daftar Barang
        //  Saat fokus di tabel keranjang: + tambah, - kurangi, Delete hapus item
        //
        // ProcessCmdKey dipanggil Windows Forms untuk SETIAP tombol yang ditekan selama fokus
        // ada di dalam halaman ini, SEBELUM kontrol yang fokus (mis. TextBox) memprosesnya.
        // Return true = tombol sudah ditangani di sini; return base... = serahkan ke proses normal.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Jangan jalankan apa-apa di mode desain Visual Studio.
            if (DesignMode) return base.ProcessCmdKey(ref msg, keyData);

            // biarkan combo box yang sedang terbuka menangani Enter/Esc/panah sendiri
            // (agar memilih item di daftar dropdown tetap normal).
            bool comboTerbuka = cmbKategori.DroppedDown || cmbMetode.DroppedDown;
            if (comboTerbuka && (keyData == Keys.Enter || keyData == Keys.Escape
                                 || keyData == Keys.Up || keyData == Keys.Down))
                return base.ProcessCmdKey(ref msg, keyData);

            switch (keyData)
            {
                // ---- pindah fokus ----
                case Keys.F5: FokusKe(txtKode); return true;
                case Keys.F6: FokusKe(txtNama); return true;
                case Keys.F7: FokusKe(nudJumlah); return true;
                case Keys.F8: FokusKeKeranjang(); return true;
                case Keys.F9: FokusKe(txtBayar); return true;
                case Keys.Control | Keys.D: FokusKe(txtDiskon); return true;

                // ---- aksi ----
                case Keys.Control | Keys.M: GantiMetodeBayar(); return true;
                case Keys.F11: IsiUangPas(); return true;
                case Keys.F12:
                case Keys.Control | Keys.Enter:
                    Bayar(); return true;
                case Keys.Control | Keys.B: Kosongkan(true); return true;
                case Keys.Escape: ResetInput(); return true;

                // ---- Enter, tergantung kontrol yang sedang aktif ----
                // ContainsFocus = true kalau kontrol itu (atau isinya) sedang memegang kursor.
                case Keys.Enter:
                    if (txtNama.ContainsFocus || nudJumlah.ContainsFocus || dgvProduk.ContainsFocus)
                    {
                        TambahDariDaftar();
                        return true;
                    }
                    if (txtDiskon.ContainsFocus || cmbMetode.ContainsFocus)
                    {
                        FokusKe(txtBayar);
                        return true;
                    }
                    break;   // Kode & Uang diterima: biarkan handler KeyDown masing-masing yang bekerja

                // ---- panah di kolom Kode/Nama menggeser pilihan di Daftar Barang ----
                case Keys.Down:
                case Keys.Up:
                    if (txtKode.ContainsFocus || txtNama.ContainsFocus)
                    {
                        GeserPilihanProduk(keyData == Keys.Down ? 1 : -1);
                        return true;
                    }
                    break;

                // ---- saat fokus di tabel keranjang ----
                case Keys.Add:                   // tombol + di keypad angka
                case Keys.Oemplus:               // tombol = / + di baris atas keyboard
                case Keys.Shift | Keys.Oemplus:  // Shift + = menghasilkan "+"
                    if (dgvKeranjang.ContainsFocus) { UbahQty(+1); return true; }
                    break;
                case Keys.Subtract:              // tombol - di keypad angka
                case Keys.OemMinus:              // tombol - di baris atas keyboard
                    if (dgvKeranjang.ContainsFocus) { UbahQty(-1); return true; }
                    break;
                case Keys.Delete:
                    if (dgvKeranjang.ContainsFocus) { HapusItem(); return true; }
                    break;
            }

            // Tombol lain (huruf, angka, dsb.) diproses seperti biasa.
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Memasang tooltip, label petunjuk pintasan, dan fokus otomatis. Dipanggil sekali dari Load.
        private void PasangPintasan()
        {
            // tooltip pada tombol
            _tipPintasan.SetToolTip(btnTambah, "Tambah ke keranjang (Enter)");
            _tipPintasan.SetToolTip(btnKurang, "Kurangi jumlah (tanda -)");
            _tipPintasan.SetToolTip(btnTambahQty, "Tambah jumlah (tanda +)");
            _tipPintasan.SetToolTip(btnHapusItem, "Hapus item (Delete)");
            _tipPintasan.SetToolTip(btnBayar, "Bayar (F12 / Ctrl+Enter)");
            _tipPintasan.SetToolTip(btnBatal, "Batalkan transaksi (Ctrl+B)");

            // petunjuk pintasan di kanan panel judul
            // Label ini dibuat lewat kode (tidak ada di designer), menempel di sisi kanan pnlJudul.
            var lbl = new Label
            {
                Dock = DockStyle.Right,
                Width = 700,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(90, 110, 140),
                Font = new Font("Segoe UI", 8.5F),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 24, 0),
                Text = "F5 Kode  •  F6 Nama  •  F7 Jumlah  •  F8 Keranjang  •  F9 Uang diterima\n" +
                       "F11 Uang Pas  •  F12 Bayar  •  Ctrl+D Diskon  •  Ctrl+M Metode  •  Ctrl+B Batal  •  Esc Reset"
            };
            pnlJudul.Controls.Add(lbl);

            // ProcessCmdKey hanya terpanggil kalau fokus ada DI DALAM halaman ini;
            // setelah klik menu di sidebar fokus masih di tombol sidebar, jadi arahkan ke kolom Kode.
            VisibleChanged += (s, e) =>
            {
                if (Visible && IsHandleCreated)
                    BeginInvoke(new Action(() => txtKode.Focus()));
            };
        }

        // Memindahkan kursor ke sebuah kontrol dan memblok isinya,
        // supaya apa yang diketik berikutnya langsung menimpa isi lama.
        private static void FokusKe(Control c)
        {
            c.Focus();
            if (c is TextBox t) t.SelectAll();
            else if (c is NumericUpDown n) n.Select(0, n.Text.Length);
        }

        // Memindahkan kursor ke tabel Keranjang; kalau belum ada baris terpilih, pilih baris pertama.
        private void FokusKeKeranjang()
        {
            dgvKeranjang.Focus();
            if (dgvKeranjang.Rows.Count > 0 && dgvKeranjang.SelectedRows.Count == 0)
            {
                dgvKeranjang.CurrentCell = dgvKeranjang.Rows[0].Cells[0];
                dgvKeranjang.Rows[0].Selected = true;
            }
        }

        // Berganti metode bayar ke pilihan berikutnya (Tunai -> Transfer -> Tunai ...).
        private void GantiMetodeBayar()
        {
            if (cmbMetode.Items.Count == 0) return;
            cmbMetode.SelectedIndex = (cmbMetode.SelectedIndex + 1) % cmbMetode.Items.Count;
        }

        /// <summary>Isi "Uang diterima" sama dengan total belanja (hanya untuk metode Tunai).</summary>
        private void IsiUangPas()
        {
            if ((cmbMetode.SelectedItem?.ToString() ?? "Tunai") != "Tunai") return;   // non-tunai sudah otomatis

            // "out _" = abaikan subtotal & diskon, hanya butuh total.
            Hitung(out _, out _, out decimal total);
            if (total <= 0) return;

            _updating = true;
            txtBayar.Text = total.ToString("N0", _id);
            _updating = false;
            Hitung();   // perbarui kembalian setelah uang diisi

            txtBayar.Focus();
            txtBayar.SelectionStart = txtBayar.TextLength;   // kursor di ujung teks
        }

        // Mengosongkan kolom pencarian (kode, nama, jumlah, kategori) — BUKAN keranjang.
        private void ResetInput()
        {
            txtKode.Clear();
            txtNama.Clear();
            nudJumlah.Value = 1;
            if (cmbKategori.Items.Count > 0) cmbKategori.SelectedIndex = 0;
            FokusKe(txtKode);
        }

        // Menggeser sorotan di Daftar Barang ke atas (-1) atau ke bawah (+1) tanpa menyentuh mouse.
        private void GeserPilihanProduk(int arah)
        {
            if (dgvProduk.Rows.Count == 0) return;

            // Posisi sekarang = baris yang disorot; kalau belum ada, mulai dari sebelum baris pertama
            // (atau setelah baris terakhir bila menekan panah atas).
            int idx = dgvProduk.SelectedRows.Count > 0
                ? dgvProduk.SelectedRows[0].Index
                : (arah > 0 ? -1 : dgvProduk.Rows.Count);

            // Clamp = jangan keluar dari batas baris pertama..terakhir.
            idx = Math.Clamp(idx + arah, 0, dgvProduk.Rows.Count - 1);

            dgvProduk.ClearSelection();
            dgvProduk.Rows[idx].Selected = true;
            dgvProduk.CurrentCell = dgvProduk.Rows[idx].Cells["colNama"];   // ikut menggulir tabel ke baris itu
        }

        // Event yang bisa dipakai form induk untuk tahu bahwa transaksi selesai.
        // Saat ini pemanggilannya dimatikan (lihat akhir Bayar), tetapi event-nya dibiarkan ada.
        public event Action<Transaksi>? TransaksiSelesai;

        // handler yang dirujuk Designer (hapus jika sudah ada di file Anda)
        // Designer menulis "tlpRoot.Paint += tlpRoot_Paint", jadi method ini harus ada walau kosong.
        private void tlpRoot_Paint(object? sender, PaintEventArgs e) { }

        private void btnBayar_Click(object sender, EventArgs e)
        {

        }
    }
}