# PumpCopy

Copy trade bot for pump.fun on Solana. Windows GUI (.NET 8, WPF). Watches
leader wallets on-chain and mirrors their bonding-curve buys and sells with
your own wallet, with sizing rules, filters and a paper mode.

Built this because the existing copy tools were either telegram bots with
custodial wallets or closed .exe files that want your private key over http.
Here the key never leaves the machine and every fill is your own transaction.

## What it does

- tracks any number of leader wallets via websocket `logsSubscribe`, decodes
  pump.fun Trade events from tx logs (exact fills, not instruction limits)
- mirrors buys with fixed SOL or proportional to the leader, per-leader
  multiplier on top
- mirrors sells proportional to your remaining position; leader full exit
  closes your ATA too
- filters: min leader size, max our SOL, max open positions, skip migrated
  curves, optional random delay before copying
- paper mode by default: simulated fills against the live curve with pnl
  accounting, no keys needed
- rpc failover between two endpoints, optional proxy for http and ws
- dark ui with live feed, session stats and rolling file logs in `logs/`

## Quick start

    cd src && dotnet run --project PumpCopy.App

First start creates `config.json` next to the exe; everything is edited from
the Config tab inside the app, no hand-editing.

Out of the box it runs paper mode with the demo feed, so you can watch the
pipeline work without funds. Add leader wallets on the Main tab. When ready
for live: switch paper off and put one base58 secret key per line into
`keys.txt` (first key trades).

## How copies are sized

- fixed mode: `fixedSol * leaderMult`, capped by `maxOurSol`
- follow mode: `leaderSol * multiplier * leaderMult`, same cap
- sells: `ourTokens * (leaderSellTokens / leaderHeldTokens)`, leader dumping
  everything means we dump everything

## Build

.NET 8 SDK, Windows (WPF).

    dotnet build src/PumpCopy.sln
    dotnet test src/PumpCopy.sln

## Known issues

- migrated (PumpSwap) positions are not sold automatically yet, v0.1 only
  skips migrated curves on entry; PumpSwap sells planned for v0.2
- live mode books positions optimistically at send time, not from on-chain
  balance diffs
- public rpc websockets rate-limit hard; use a paid rpc if you track more
  than a few wallets
- seeds mode stores the mnemonic in config.json plaintext. use keys mode

## License

MIT
