// Daftar kode ICD-10 yang paling sering dipakai di klinik pratama/utama (rawat jalan), untuk pilihan diagnosis dokter.
// Bukan daftar ICD-10 lengkap (ribuan kode). Untuk daftar resmi lengkap, nanti dimuat dari master Kemenkes/BPJS.

export interface KodeIcd { kode: string; nama: string }

export const ICD10: KodeIcd[] = [
  // Infeksi
  { kode: 'A01.0', nama: 'Demam tifoid' },
  { kode: 'A09', nama: 'Diare dan gastroenteritis' },
  { kode: 'A15.0', nama: 'Tuberkulosis paru' },
  { kode: 'A90', nama: 'Demam dengue' },
  { kode: 'A91', nama: 'Demam berdarah dengue' },
  { kode: 'B01.9', nama: 'Varisela (cacar air)' },
  { kode: 'B02.9', nama: 'Herpes zoster' },
  { kode: 'B35.4', nama: 'Tinea korporis' },
  { kode: 'B36.0', nama: 'Pitiriasis versikolor (panu)' },
  { kode: 'B37.0', nama: 'Kandidiasis oral' },
  { kode: 'B86', nama: 'Skabies' },
  // Darah, endokrin, metabolik
  { kode: 'D64.9', nama: 'Anemia' },
  { kode: 'E11.9', nama: 'Diabetes melitus tipe 2' },
  { kode: 'E78.5', nama: 'Hiperlipidemia' },
  { kode: 'E79.0', nama: 'Hiperurisemia' },
  { kode: 'E86', nama: 'Dehidrasi' },
  // Jiwa dan saraf
  { kode: 'F41.9', nama: 'Gangguan cemas' },
  { kode: 'G43.9', nama: 'Migren' },
  { kode: 'G44.2', nama: 'Sakit kepala tipe tegang' },
  // Mata dan telinga
  { kode: 'H10.9', nama: 'Konjungtivitis' },
  { kode: 'H61.2', nama: 'Serumen prop' },
  { kode: 'H66.9', nama: 'Otitis media' },
  // Jantung dan pembuluh darah
  { kode: 'I10', nama: 'Hipertensi esensial' },
  { kode: 'I25.9', nama: 'Penyakit jantung iskemik kronik' },
  // Pernapasan
  { kode: 'J00', nama: 'Nasofaringitis akut (common cold)' },
  { kode: 'J01.9', nama: 'Sinusitis akut' },
  { kode: 'J02.9', nama: 'Faringitis akut' },
  { kode: 'J03.9', nama: 'Tonsilitis akut' },
  { kode: 'J06.9', nama: 'Infeksi saluran pernapasan atas akut' },
  { kode: 'J18.9', nama: 'Pneumonia' },
  { kode: 'J20.9', nama: 'Bronkitis akut' },
  { kode: 'J30.4', nama: 'Rinitis alergi' },
  { kode: 'J45.9', nama: 'Asma' },
  // Gigi dan mulut
  { kode: 'K02.9', nama: 'Karies gigi' },
  { kode: 'K03.6', nama: 'Karang gigi (kalkulus)' },
  { kode: 'K04.0', nama: 'Pulpitis' },
  { kode: 'K04.7', nama: 'Abses periapikal' },
  { kode: 'K05.1', nama: 'Gingivitis kronik' },
  // Pencernaan
  { kode: 'K21.9', nama: 'Penyakit refluks gastroesofagus (GERD)' },
  { kode: 'K29.7', nama: 'Gastritis' },
  { kode: 'K30', nama: 'Dispepsia' },
  { kode: 'K35.8', nama: 'Apendisitis akut' },
  { kode: 'K59.0', nama: 'Konstipasi' },
  // Kulit
  { kode: 'L01.0', nama: 'Impetigo' },
  { kode: 'L02.9', nama: 'Abses kulit, furunkel' },
  { kode: 'L20.9', nama: 'Dermatitis atopik' },
  { kode: 'L23.9', nama: 'Dermatitis kontak alergi' },
  { kode: 'L50.9', nama: 'Urtikaria' },
  // Otot dan sendi
  { kode: 'M10.9', nama: 'Gout' },
  { kode: 'M17.9', nama: 'Osteoartritis lutut' },
  { kode: 'M54.5', nama: 'Nyeri punggung bawah' },
  { kode: 'M79.1', nama: 'Mialgia' },
  // Saluran kemih dan kandungan
  { kode: 'N39.0', nama: 'Infeksi saluran kemih' },
  { kode: 'N76.0', nama: 'Vaginitis akut' },
  { kode: 'O21.0', nama: 'Hiperemesis gravidarum ringan' },
  // Gejala
  { kode: 'R05', nama: 'Batuk' },
  { kode: 'R10.4', nama: 'Nyeri perut' },
  { kode: 'R11', nama: 'Mual dan muntah' },
  { kode: 'R50.9', nama: 'Demam' },
  { kode: 'R51', nama: 'Sakit kepala' },
  // Cedera
  { kode: 'S01.9', nama: 'Luka terbuka kepala' },
  { kode: 'S61.9', nama: 'Luka terbuka tangan' },
  { kode: 'S81.9', nama: 'Luka terbuka tungkai bawah' },
  { kode: 'T14.0', nama: 'Luka lecet / cedera superfisial' },
  { kode: 'T78.4', nama: 'Reaksi alergi' },
  // Kunjungan non-penyakit
  { kode: 'Z00.0', nama: 'Pemeriksaan kesehatan umum' },
  { kode: 'Z02.7', nama: 'Pembuatan surat keterangan dokter' },
  { kode: 'Z09.9', nama: 'Kontrol setelah pengobatan' },
  { kode: 'Z30.0', nama: 'Konseling kontrasepsi' },
  { kode: 'Z34.9', nama: 'Pengawasan kehamilan normal' },
  { kode: 'Z76.0', nama: 'Pemberian ulang resep' },
];

/** "J06.9 · Infeksi saluran ..." atau "J06.9" -> kode yang ada di daftar, atau null. */
export function kodeIcdDari(teks: string): string | null {
  const kode = teks.split('·')[0].trim().toUpperCase();
  return ICD10.some((d) => d.kode === kode) ? kode : null;
}

export function labelIcd(kode: string | null | undefined): string {
  const d = ICD10.find((x) => x.kode === kode);
  return d ? `${d.kode} · ${d.nama}` : kode ?? '';
}
