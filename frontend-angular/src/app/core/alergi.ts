import { punyaAlergi } from './model';

// Pengecekan alergi obat saat dokter menulis resep. Hanya alat bantu (peringatan), keputusan tetap di dokter.
// Nama dirapikan dulu supaya ejaan Inggris dan Indonesia dianggap sama: "Amoxicillin" = "Amoksisilin",
// "Paracetamol" = "Parasetamol". Alergi golongan (mis. "penisilin") juga mencocokkan obat anggotanya.

const GOLONGAN: Record<string, string[]> = {
  penisilin: ['amoksisilin', 'ampisilin', 'penisilin', 'kloksasilin', 'dikloksasilin'],
  sefalosporin: ['sefadroksil', 'sefaleksin', 'sefiksim', 'seftriakson', 'sefotaksim', 'sefuroksim'],
  sulfa: ['kotrimoksazol', 'sulfametoksazol', 'sulfadiazin'],
  oains: ['ibuprofen', 'asam mefenamat', 'mefenamat', 'diklofenak', 'piroksikam', 'meloksikam', 'ketoprofen', 'naproksen', 'aspirin', 'asetosal'],
  nsaid: ['ibuprofen', 'asam mefenamat', 'mefenamat', 'diklofenak', 'piroksikam', 'meloksikam', 'ketoprofen', 'naproksen', 'aspirin', 'asetosal'],
  aspirin: ['aspirin', 'asetosal'],
};

/** Huruf kecil, ejaan Inggris -> Indonesia (c sebelum e/i -> s, c lain -> k, x -> ks, ph -> f), huruf dobel dirapatkan. */
export function rapikanNama(s: string): string {
  return s.toLowerCase()
    .replace(/ph/g, 'f')
    .replace(/x/g, 'ks')
    .replace(/c(?=[eiy])/g, 's')
    .replace(/c/g, 'k')
    .replace(/([a-z])\1+/g, '$1')
    .replace(/\s+/g, ' ')
    .trim();
}

/**
 * Alergi pasien yang cocok dengan obat ini, atau null bila tidak ada.
 * Contoh: cocokAlergi("Penisilin, seafood", "Amoxicillin 500 mg") -> "Penisilin".
 */
export function cocokAlergi(alergi: string | null | undefined, namaObat: string): string | null {
  if (!punyaAlergi(alergi)) return null;
  const obat = rapikanNama(namaObat);
  for (const asli of alergi!.split(/[,;/]|\bdan\b/i)) {
    const isi = asli.replace(/\(.*?\)/g, '').trim();
    if (isi.length < 4) continue;
    const kata = rapikanNama(isi);
    // Nama zat obat biasanya kata pertama ("Amoksisilin 500 mg"); kata pendek seperti "asam" diabaikan supaya tidak salah cocok.
    const zat = obat.split(' ')[0];
    if (obat.includes(kata) || (zat.length >= 5 && kata.includes(zat))) return isi;
    const anggota = Object.entries(GOLONGAN).find(([g]) => kata.includes(g))?.[1] ?? [];
    if (anggota.some((a) => obat.includes(a))) return isi;
  }
  return null;
}
