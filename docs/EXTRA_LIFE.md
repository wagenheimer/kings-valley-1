# Score-earned extra life sound

The native SumaPuntos routine at 4412 updates packed BCD score bytes E049..E04B and checks the extra-life counter at E052 only when the ten-thousand block increases. The counter starts at zero and advances by BCD 2 after an award: the first reward is at 10,000 points, then 30,000, 50,000 and so on through 990,000. Counter overflow stores FF; score wrap does not award another life.

ExtraLifeRules observes actual score changes. Restoring an attempt's score is a baseline operation, so a retry cannot earn the same reward twice. A new run resets the counter. PlayerLifeCycle increments the native byte-sized reserve count, and the session requests original sound ID 10 for the award. The sound already comes from the supplied cartridge's validated audio package.

The original reserve increment is byte-sized and has no invented 99-life cap. The controlled native audit compares the reward counter and reserve count after 2000 native 500-point additions including the score wrap. These are MiniMsx comparisons, not hardware validation.

Verification on all four supported cartridges passed 2000 score additions each (8000 total), with 50 rewards per cartridge, matching native reserve and counter bytes through score wrap. Private evidence: `artifacts/extra-life-audit-<sha1>/extra-life-audit.json`.
