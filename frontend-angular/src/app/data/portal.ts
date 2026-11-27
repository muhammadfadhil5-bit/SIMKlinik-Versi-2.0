// Isi tetap untuk halaman portal pasien.

export const PENJAMIN = ['Umum', 'BPJS Kesehatan', 'Asuransi Swasta'];

export const METODE_BAYAR = ['Bayar di klinik', 'QRIS', 'Virtual account', 'E-wallet', 'Kartu debit/kredit'];

export interface Paket {
  nama: string;
  harga: number;
  isi: string[];
  unggulan?: boolean;
}

export const PAKET: Paket[] = [
  { nama: 'Cek Dasar', harga: 175000, isi: ['Konsultasi dokter umum', 'Tanda vital', 'Gula darah sewaktu', 'Kolesterol total'] },
  { nama: 'Cek Lengkap', harga: 390000, isi: ['Semua isi Cek Dasar', 'Darah lengkap', 'Urin lengkap', 'Pembahasan hasil bersama dokter'], unggulan: true },
  { nama: 'Cek Kerja', harga: 520000, isi: ['Semua isi Cek Lengkap', 'Rontgen thorax', 'Surat keterangan sehat'] },
];

