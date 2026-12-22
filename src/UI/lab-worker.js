import { seedAt, simulate } from './lab-run.js';

self.onmessage = ({ data: { config, count } }) => {
  for (let i = 0; i < count; i++) {
    const row = simulate({ ...config, Seed: seedAt(config.Seed, i) });
    self.postMessage(row);
  }
};
