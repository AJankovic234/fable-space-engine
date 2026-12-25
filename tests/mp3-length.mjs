import {readFileSync} from 'node:fs';

const RATES = [[11025, 12000, 8000], null, [22050, 24000, 16000], [44100, 48000, 32000]];
const KBPS_1 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
const KBPS_2 = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];

/** Exact playing time of an MP3 in seconds, without the padding of the encoder. */
export function mp3Seconds(file) {
  const buf = readFileSync(file);
  let o = buf.toString('latin1', 0, 3) === 'ID3'
    ? 10 + ((buf[6] << 21) | (buf[7] << 14) | (buf[8] << 7) | buf[9]) : 0;
  let samples = 0, rate = 0, first = true;
  while (o + 4 <= buf.length && buf[o] === 0xff && (buf[o + 1] & 0xe0) === 0xe0) {
    const version = (buf[o + 1] >> 3) & 3, mono = (buf[o + 3] >> 6) === 3;
    rate = RATES[version][(buf[o + 2] >> 2) & 3];
    const perFrame = version === 3 ? 1152 : 576;
    const kbps = (version === 3 ? KBPS_1 : KBPS_2)[buf[o + 2] >> 4];
    const size = Math.floor(perFrame / 8 * kbps * 1000 / rate) + ((buf[o + 2] >> 1) & 1);
    const tag = o + 4 + (version === 3 ? (mono ? 17 : 32) : (mono ? 9 : 17));
    const name = buf.toString('latin1', tag, tag + 4);
    if (first && (name === 'Xing' || name === 'Info')) {
      const d = tag + 141;
      samples -= (buf[d] << 4) | (buf[d + 1] >> 4);
      samples -= ((buf[d + 1] & 15) << 8) | buf[d + 2];
    } else samples += perFrame;
    first = false;
    o += size;
  }
  return samples / rate;
}
