using System.ComponentModel;
using System.Text.Json;

namespace GUedang
{
    /// <summary>Satu lapisan stok = satu kali barang masuk dengan harga tertentu.</summary>
    public class LapisanStok
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kode { get; set; } = "";
        public DateTime Tanggal { get; set; } = DateTime.Now;
        public int JumlahAwal { get; set; }
        public int Sisa { get; set; }
        public decimal HargaBeli { get; set; }
        public decimal HargaJual { get; set; }
        public string Sumber { get; set; } = "";       // "Stok awal" | "Barang masuk" | "Tambah stok"
        public string Keterangan { get; set; } = "";
        public DateTime? Kedaluwarsa { get; set; }     // null = tidak punya tanggal kedaluwarsa
        public int Dibuang { get; set; }               // jumlah yang dikeluarkan otomatis karena kedaluwarsa
    }

    public class PeristiwaHarga
    {
        public DateTime Tanggal { get; set; } = DateTime.Now;
        public string Kode { get; set; } = "";
        public string Jenis { get; set; } = "";
        public decimal HargaLama { get; set; }
        public decimal HargaBaru { get; set; }
        public string Keterangan { get; set; } = "";
    }

    /// <summary>Hasil pembagian jumlah ke lapisan stok.</summary>
    public class AlokasiFifo
    {
        public string LapisanId { get; set; } = "";
        public int Qty { get; set; }
        public decimal HargaJual { get; set; }
        public decimal HargaBeli { get; set; }
    }

    public class DataLapisan
    {
        public List<LapisanStok> Lapisan { get; set; } = new();
        public List<PeristiwaHarga> Peristiwa { get; set; } = new();
    }

    /// <summary>Kategori yang barangnya bisa kedaluwarsa (tanggal wajib diisi). Tambah/ubah sesuai tokomu.</summary>
    public static class AturanKedaluwarsa
    {
        private static readonly string[] KataKunci =
        {
            "makanan", "minuman", "bumbu", "snack", "camilan", "roti", "kue", "susu",
            "obat", "vitamin", "frozen", "beku", "buah", "sayur", "daging", "ikan", "telur"
        };

        public static bool BisaKedaluwarsa(string? kategori)
        {
            if (string.IsNullOrWhiteSpace(kategori)) return false;
            return KataKunci.Any(k => kategori.Contains(k, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Mengecek tiap menit dan saat aplikasi dibuka: stok yang sudah kedaluwarsa dikeluarkan sendiri.</summary>
    public static class PenjagaKedaluwarsa
    {
        private static System.Windows.Forms.Timer? _timer;

        public static void Mulai()
        {
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            if (_timer != null) return;

            LapisanStokStore.KeluarkanKedaluwarsa();

            _timer = new System.Windows.Forms.Timer { Interval = 60_000 };
            _timer.Tick += (s, e) => LapisanStokStore.KeluarkanKedaluwarsa();
            _timer.Start();
        }
    }

    public static class LapisanStokStore
    {
        private static readonly object _lock = new();
        private static readonly string _folder = Path.Combine(AppContext.BaseDirectory, "Data");
        private static readonly string _file = Path.Combine(_folder, "lapisan_stok.json");
        private static readonly JsonSerializerOptions _opt = new() { WriteIndented = true };
        private static DataLapisan? _cache;
        private static bool _sedangProses;

        private static bool Sama(string a, string b) =>
            a.Equals(b, StringComparison.OrdinalIgnoreCase);

        // ---------- baca ----------
        /// <summary>Lapisan satu barang, urut dari yang paling lama (dijual lebih dulu).</summary>
        public static List<LapisanStok> Lapisan(string kode)
        {
            lock (_lock)
            {
                return Load().Lapisan
                    .Where(x => Sama(x.Kode, kode))
                    .OrderBy(x => x.Tanggal)
                    .Select(Salin).ToList();
            }
        }

        public static List<PeristiwaHarga> Peristiwa(string kode)
        {
            lock (_lock)
            {
                return Load().Peristiwa
                    .Where(x => Sama(x.Kode, kode))
                    .OrderBy(x => x.Tanggal).ToList();
            }
        }

        /// <summary>Harga jual yang berlaku sekarang (lapisan tertua yang masih ada sisa).</summary>
        public static decimal HargaJualAktif(string kode)
        {
            KeluarkanKedaluwarsa();
            Sinkronkan(kode);
            lock (_lock)
            {
                var l = Load().Lapisan
                    .Where(x => Sama(x.Kode, kode) && x.Sisa > 0)
                    .OrderBy(x => x.Tanggal).FirstOrDefault();
                if (l != null) return l.HargaJual;
            }
            return BarangStore.GetByKode(kode)?.HargaJual ?? 0;
        }

        /// <summary>Pratinjau: jumlah ini akan diambil dari lapisan mana saja (belum mengubah apa pun).</summary>
        public static List<AlokasiFifo> HitungFifo(string kode, int qty)
        {
            KeluarkanKedaluwarsa();
            Sinkronkan(kode);
            var hasil = new List<AlokasiFifo>();
            lock (_lock)
            {
                int sisaQty = qty;
                foreach (var l in Load().Lapisan
                             .Where(x => Sama(x.Kode, kode))
                             .OrderBy(x => x.Tanggal))
                {
                    if (sisaQty <= 0) break;
                    if (l.Sisa <= 0) continue;

                    int ambil = Math.Min(l.Sisa, sisaQty);
                    hasil.Add(new AlokasiFifo
                    {
                        LapisanId = l.Id,
                        Qty = ambil,
                        HargaJual = l.HargaJual,
                        HargaBeli = l.HargaBeli
                    });
                    sisaQty -= ambil;
                }
            }
            return hasil;
        }

        // ---------- tulis ----------
        /// <summary>
        /// Samakan jumlah semua lapisan dengan Stok barang.
        /// Kurang  -> buat lapisan "Stok awal" (stok lama sebelum FIFO).
        /// Berlebih -> potong dari lapisan tertua (mis. setelah Barang Keluar / penyesuaian).
        /// </summary>
        public static void Sinkronkan(string kode)
        {
            var b = BarangStore.GetByKode(kode);
            if (b == null) return;

            lock (_lock)
            {
                var d = Load();
                var lap = d.Lapisan.Where(x => Sama(x.Kode, kode)).OrderBy(x => x.Tanggal).ToList();
                int total = lap.Sum(x => x.Sisa);

                if (total < b.Stok)
                {
                    int selisih = b.Stok - total;
                    d.Lapisan.Add(new LapisanStok
                    {
                        Kode = b.Kode,
                        Tanggal = lap.Count > 0 ? lap.Min(x => x.Tanggal).AddMinutes(-1) : DateTime.Now,
                        JumlahAwal = selisih,
                        Sisa = selisih,
                        HargaBeli = b.HargaBeli,
                        HargaJual = b.HargaJual,
                        Sumber = "Stok awal",
                        Keterangan = "Stok yang sudah ada sebelum FIFO"
                    });
                    Simpan(d);
                }
                else if (total > b.Stok)
                {
                    Kurangi(lap, total - b.Stok);
                    Simpan(d);
                }
            }
        }

        /// <summary>Stok baru masuk = lapisan baru, antri di belakang stok lama.</summary>
        public static void TambahLapisan(string kode, int jumlah, decimal hargaBeli, decimal hargaJual,
                                         string sumber = "Barang masuk", string keterangan = "",
                                         DateTime? kedaluwarsa = null)
        {
            if (jumlah <= 0) return;
            lock (_lock)
            {
                var d = Load();
                d.Lapisan.Add(new LapisanStok
                {
                    Kode = kode,
                    Tanggal = DateTime.Now,
                    JumlahAwal = jumlah,
                    Sisa = jumlah,
                    HargaBeli = hargaBeli,
                    HargaJual = hargaJual,
                    Sumber = sumber,
                    Keterangan = keterangan,
                    Kedaluwarsa = kedaluwarsa?.Date
                });
                Simpan(d);
            }
        }

        /// <summary>Dipanggil setelah stok barang berkurang karena penjualan.</summary>
        public static void Konsumsi(string kode, int qty)
        {
            lock (_lock)
            {
                var d = Load();
                var lap = d.Lapisan.Where(x => Sama(x.Kode, kode)).OrderBy(x => x.Tanggal).ToList();
                Kurangi(lap, qty);
                Simpan(d);
            }
        }

        /// <summary>
        /// Harga jual berubah. Berlaku untuk lapisan yang belum mulai terjual;
        /// lapisan yang sudah mulai terjual tetap memakai harga lamanya.
        /// </summary>
        public static void TerapkanHargaJual(string kode, decimal hargaLama, decimal hargaBaru)
        {
            if (hargaLama == hargaBaru) return;
            lock (_lock)
            {
                var d = Load();
                foreach (var l in d.Lapisan.Where(x => Sama(x.Kode, kode)))
                    if (l.Sisa > 0 && l.Sisa == l.JumlahAwal)
                        l.HargaJual = hargaBaru;

                d.Peristiwa.Add(new PeristiwaHarga
                {
                    Tanggal = DateTime.Now,
                    Kode = kode,
                    Jenis = hargaBaru > hargaLama ? "Harga jual naik" : "Harga jual turun",
                    HargaLama = hargaLama,
                    HargaBaru = hargaBaru
                });
                Simpan(d);
            }
        }

        /// <summary>
        /// Admin mendaftarkan harga baru untuk barang yang namanya sama.
        /// Lapisan stok yang sudah ada TIDAK diubah. Harga baru dipakai stok yang masuk berikutnya.
        /// </summary>
        public static void DaftarkanHargaBaru(string kode, decimal jualLama, decimal jualBaru, string keterangan)
        {
            lock (_lock)
            {
                var d = Load();
                d.Peristiwa.Add(new PeristiwaHarga
                {
                    Tanggal = DateTime.Now,
                    Kode = kode,
                    Jenis = "Harga baru",
                    HargaLama = jualLama,
                    HargaBaru = jualBaru,
                    Keterangan = keterangan
                });
                Simpan(d);
            }
        }

        /// <summary>
        /// Stok yang sudah mencapai tanggal kedaluwarsa dikeluarkan otomatis:
        /// stok barang berkurang, dicatat di Barang Keluar dan Riwayat Gudang (oleh "Sistem").
        /// Mengembalikan jumlah unit yang dikeluarkan.
        /// </summary>
        public static int KeluarkanKedaluwarsa()
        {
            if (_sedangProses) return 0;
            DateTime hariIni = DateTime.Today;

            List<string> daftarKode;
            lock (_lock)
            {
                daftarKode = Load().Lapisan
                    .Where(x => x.Sisa > 0 && x.Kedaluwarsa.HasValue && x.Kedaluwarsa.Value.Date <= hariIni)
                    .Select(x => x.Kode)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }
            if (daftarKode.Count == 0) return 0;

            _sedangProses = true;
            int totalDibuang = 0;
            try
            {
                foreach (string kode in daftarKode)
                {
                    var barang = BarangStore.GetByKode(kode);
                    if (barang == null) continue;

                    Sinkronkan(kode);   // samakan lapisan dengan stok sebelum dikeluarkan

                    List<LapisanStok> kedaluwarsa;
                    lock (_lock)
                    {
                        kedaluwarsa = Load().Lapisan
                            .Where(x => Sama(x.Kode, kode) && x.Sisa > 0 &&
                                        x.Kedaluwarsa.HasValue && x.Kedaluwarsa.Value.Date <= hariIni)
                            .OrderBy(x => x.Tanggal)
                            .Select(Salin).ToList();
                    }

                    foreach (var l in kedaluwarsa)
                    {
                        int jumlah = l.Sisa;
                        if (!BarangStore.UbahStok(kode, -jumlah)) continue;   // stok tidak cukup: jangan dipaksa

                        lock (_lock)
                        {
                            var d = Load();
                            var asli = d.Lapisan.FirstOrDefault(x => x.Id == l.Id);
                            if (asli != null)
                            {
                                asli.Dibuang += asli.Sisa;
                                asli.Sisa = 0;
                                Simpan(d);
                            }
                        }

                        string ket = "Otomatis: kedaluwarsa " + l.Kedaluwarsa!.Value.ToString("dd/MM/yyyy");
                        int stokAkhir = BarangStore.GetByKode(kode)?.Stok ?? 0;

                        BarangKeluarStore.Tambah(new BarangKeluar
                        {
                            Tanggal = DateTime.Now,
                            Kode = kode,
                            Nama = barang.Nama,
                            Jumlah = jumlah,
                            HargaBeli = l.HargaBeli,
                            Tujuan = "Kadaluarsa",
                            Keterangan = ket,
                            Petugas = "Sistem"
                        });
                        StoreRiwayatGudang.Catat("Keluar", kode, barang.Nama, jumlah, stokAkhir,
                            "Kadaluarsa", ket, "Sistem");

                        totalDibuang += jumlah;
                    }
                }
            }
            finally
            {
                _sedangProses = false;
            }
            return totalDibuang;
        }

        public static void HapusBarang(string kode)
        {
            lock (_lock)
            {
                var d = Load();
                d.Lapisan.RemoveAll(x => Sama(x.Kode, kode));
                d.Peristiwa.RemoveAll(x => Sama(x.Kode, kode));
                Simpan(d);
            }
        }

        // ---------- internal ----------
        private static void Kurangi(List<LapisanStok> urut, int qty)
        {
            foreach (var l in urut)
            {
                if (qty <= 0) break;
                int ambil = Math.Min(l.Sisa, qty);
                l.Sisa -= ambil;
                qty -= ambil;
            }
        }

        private static LapisanStok Salin(LapisanStok l) => new()
        {
            Id = l.Id,
            Kode = l.Kode,
            Tanggal = l.Tanggal,
            JumlahAwal = l.JumlahAwal,
            Sisa = l.Sisa,
            HargaBeli = l.HargaBeli,
            HargaJual = l.HargaJual,
            Sumber = l.Sumber,
            Keterangan = l.Keterangan,
            Kedaluwarsa = l.Kedaluwarsa,
            Dibuang = l.Dibuang
        };

        private static DataLapisan Load()
        {
            if (_cache != null) return _cache;
            try
            {
                if (File.Exists(_file))
                    _cache = JsonSerializer.Deserialize<DataLapisan>(File.ReadAllText(_file)) ?? new();
                else
                    _cache = new();
            }
            catch (JsonException)
            {
                File.Copy(_file, _file + ".rusak", true);
                _cache = new();
            }
            return _cache;
        }

        private static void Simpan(DataLapisan d)
        {
            Directory.CreateDirectory(_folder);
            string tmp = _file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(d, _opt));
            File.Move(tmp, _file, true);
            _cache = d;
        }
    }
}