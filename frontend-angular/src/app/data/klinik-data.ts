// Data tetap untuk halaman petugas, ditambah data yang belum memiliki API.

export const ICD10 = [
  { kode: 'J06.9', nama: 'Infeksi saluran pernapasan atas akut' },
  { kode: 'K29.7', nama: 'Gastritis' },
  { kode: 'I10', nama: 'Hipertensi esensial' },
  { kode: 'E11.9', nama: 'Diabetes melitus tipe 2' },
  { kode: 'A09', nama: 'Diare dan gastroenteritis' },
  { kode: 'K04.0', nama: 'Pulpitis' },
  { kode: 'K02.9', nama: 'Karies gigi' },
  { kode: 'Z34.9', nama: 'Pengawasan kehamilan normal' },
  { kode: 'R50.9', nama: 'Demam' },
];


/** Daftar pemeriksaan untuk ditampilkan di halaman publik. Harga dan daftar resmi ada di tabel pemeriksaan_lab. */
export const PEMERIKSAAN_LAB = [
  { id: 1, nama: 'Darah Lengkap', harga: 85000, rujukan: 'Hb 12-16 g/dL' },
  { id: 2, nama: 'Gula Darah Sewaktu', harga: 30000, rujukan: '< 140 mg/dL' },
  { id: 3, nama: 'Kolesterol Total', harga: 45000, rujukan: '< 200 mg/dL' },
  { id: 4, nama: 'Urin Lengkap', harga: 50000, rujukan: 'Normal' },
  { id: 5, nama: 'Rontgen Thorax', harga: 150000, rujukan: 'Kesan normal' },
];

export interface InfoStatus {
  label: string;
  lokasi: string;
  badge: string;
}

export const STATUS: Record<string, InfoStatus> = {
  REGISTERED: { label: 'Terdaftar', lokasi: 'Meja pendaftaran', badge: 'badge-neutral badge-outline' },
  WAITING: { label: 'Menunggu', lokasi: 'Ruang tunggu', badge: 'badge-warning' },
  TRIAGE: { label: 'Triage', lokasi: 'Ruang perawat', badge: 'badge-info' },
  IN_CONSULTATION: { label: 'Diperiksa dokter', lokasi: 'Ruang dokter', badge: 'badge-primary' },
  SUPPORTING_SERVICE: { label: 'Lab & radiologi', lokasi: 'Laboratorium', badge: 'badge-info badge-outline' },
  BILLING: { label: 'Kasir & farmasi', lokasi: 'Kasir dan farmasi', badge: 'badge-secondary' },
  COMPLETED: { label: 'Selesai', lokasi: 'Pelayanan selesai', badge: 'badge-success' },
  CANCELLED: { label: 'Batal', lokasi: 'Kunjungan dibatalkan', badge: 'badge-error badge-outline' },
  NO_SHOW: { label: 'Tidak hadir', lokasi: 'Pasien tidak hadir', badge: 'badge-error badge-outline' },
};

export const ALUR_STATUS = ['REGISTERED', 'WAITING', 'TRIAGE', 'IN_CONSULTATION', 'BILLING', 'COMPLETED'];

export const PERAN = [
  { id: 'SuperAdmin', username: 'superadmin', nama: 'Super Admin', tugas: 'Master data dan pengaturan' },
  { id: 'Owner', username: 'owner', nama: 'Owner', tugas: 'Dashboard dan laporan' },
  { id: 'KepalaKlinik', username: 'kepalaklinik', nama: 'Kepala Klinik', tugas: 'Monitoring operasional' },
  { id: 'Pendaftaran', username: 'pendaftaran', nama: 'Petugas Pendaftaran', tugas: 'Pasien, kunjungan, antrean' },
  { id: 'Perawat', username: 'perawat', nama: 'Perawat', tugas: 'Triage dan tanda vital' },
  { id: 'Dokter', username: 'dokter', nama: 'Dokter', tugas: 'Pemeriksaan, resep, order lab' },
  { id: 'Laboratorium', username: 'lab', nama: 'Petugas Laboratorium', tugas: 'Sampel, hasil, validasi' },
  { id: 'Farmasi', username: 'farmasi', nama: 'Petugas Farmasi', tugas: 'Resep dan penyerahan obat' },
  { id: 'Kasir', username: 'kasir', nama: 'Kasir', tugas: 'Tagihan dan pembayaran' },
  { id: 'Apotek', username: 'apotek', nama: 'Petugas Apotek', tugas: 'Pesanan obat online dan stok apotek' },
];
