// Fungsi bantu format yang dipakai banyak halaman.

/** Jam sekarang dalam format "HH.mm", sama dengan format jam praktik dokter. */
export const jamSekarang = (): string =>
  new Date().toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit', hour12: false }).replace(':', '.');

/** Tanggal lokal dalam format "YYYY-MM-DD" (tanpa geser zona waktu seperti toISOString). */
export const isoLokal = (d: Date = new Date()): string =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

export const rupiah = (n: number | null | undefined): string => 'Rp' + Number(n || 0).toLocaleString('id-ID');

export const tanggalPanjang = (iso: string): string =>
  new Date(`${iso}T00:00:00`).toLocaleDateString('id-ID', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });

/** Inisial nama dokter tanpa gelar "dr." atau "drg.", misalnya "dr. Rania Maheswari" -> "RM". */
export const inisial = (nama: string): string =>
  nama.replace(/^drg?\.\s/, '').split(' ').slice(0, 2).map((x) => x[0]).join('');
