# Agent instructions

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod repo in the Meitou-Modding-Ecosystem org. GPL-3.0-or-later.
`CLAUDE.md` is canonical; keep `AGENTS.md` identical. Everything above `## This repo

- Tin-Fist's House of Pancakes (`HouseOfPancakes/`, mod id `house.of.pancakes`, slug `tin-fists-house-of-pancakes`; docs
  `docs/house-of-pancakes.md`): a restaurant with 3x3 grid recipes. No frameworks: `engine` follows the newest upstream tag (`engine-update.yml`).
- Recipes are never listed in full (the grids outnumber anything storable): a recipe is named from a hash of the save's seed and its grid the
  first time it is seen, and the save's recipe book keeps that name for good. Balance numbers (prices, tips, timings) are the owner's: ask.
- Shares decorations with Bathhouse both ways when both load (by record id, no assembly reference). Player text: no dashes or semicolons.
