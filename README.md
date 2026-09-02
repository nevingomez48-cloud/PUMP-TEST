# PumpCopy

![PumpCopy](docs/screen-main.png)

Copy trade bot for pump.fun on Solana. Windows GUI (.NET 8, WPF). Watches
leader wallets on-chain and mirrors their bonding-curve buys and sells with
your own wallet, with sizing rules, filters and a paper mode.

Built this because the existing copy tools were either telegram bots with
custodial wallets or closed .exe files that want your private key over http.
Here the key never leaves the machine and every fill is your own transaction.

Quick start below; the full per-tab configuration guide with screenshots
lives in [SETUP.md](SETUP.md).

## Features

Built with .NET 8 / C# / WPF (hand-rolled dark theme, no ui kits), Solnet SDK
(Solana.Rpc, Solana.Wallet, Solana.Programs 8.7.0) for rpc, websockets and tx
building, and our own Solgrid.Pumpfun SDK for pump.fun instructions (v1/v2 +
PumpSwap), account types, Trade event decoding and trade routing.

- tracks any number of leader wallets via websocket `logsSubscribe`, decodes
  pump.fun Trade events from tx logs (exact fills, not instruction limits)
- mirrors buys with fixed SOL or proportional to the leader, per-leader
  multiplier on top
- mirrors sells proportional to your remaining position; leader full exit
  closes your ATA too
- filters: min leader size, max our SOL, max open positions, skip migrated
  curves, optional random delay before copying
- paper mode: simulated fills against the live curve with pnl accounting,
  no keys needed; demo feed generates synthetic leader activity so you can
  watch the whole find -> copy -> sell pipeline without funds
- rpc failover between two endpoints, optional proxy for http and ws
- live feed table, session stats (copied / skipped / errors / pnl), rolling
  file logs in `logs/`
- everything configured inside the app, saved to `config.json`

## Requirements

- Windows 10/11 x64
- .NET 8 Runtime — https://dotnet.microsoft.com/en-us/download/dotnet/8.0
  (self-contained release build runs without it)
- a Solana wallet with some SOL for trades + fees
- an RPC endpoint: public `https://api.mainnet-beta.solana.com` works for
  watching a couple of wallets, paid rpc (helius, triton, quicknode) once
  you track more or trade live
- optional: http proxy

> **Warning:** never put your main wallet into a trading bot. Create a fresh
> wallet, fund it only with what you are ready to lose, and use that. The bot
> signs locally and the key never leaves your disk, but hot keys on a
> connected windows machine are hot keys.

## Installation Guide

Release (self-contained, no runtime install needed):

1. download `PumpCopy-win-x64-0.2.0.zip` from Releases
2. unpack anywhere, run `PumpCopy.App.exe`
3. first start creates `config.json` next to the exe
4. Connection tab: set RPC 1 (and more for failover), Trading tab: keep
   paper mode checked for the first run, press save
5. Main tab: add leader wallets, press START — you should see the feed move

Going live:

6. create a fresh wallet (see warning above), Wallet tab: import .txt or
   add key (one base58 secret per line), pick the trading wallet with the
   radio, save
7. Trading tab: uncheck paper mode, set your size / slippage / priority fee,
   save, START again

From source:

    git clone <repo>
    dotnet run --project src/PumpCopy.App

## Usage

- first run: leave paper + demo feed on. watch how leader trades turn into
  copies, positions and pnl before risking anything
- finding leaders: pump.fun leaderboard and trader tabs, birdeye/gmgn smart
  money lists, solscan top traders on tokens that actually ran. good signs:
  early entries, staged sells, holds longer than 30s, winrate over ~50%
  across 20+ trades. avoid wallets that buy and dump in one tx, that is
  bundler noise, not a trader
- finding tokens: you don't. the leader picks the token, that is the point.
  but watch what your leaders touch — if a wallet keeps hitting migrated
  gems, raise max positions and lower min leader SOL
- min leader SOL: keeps dust and wash trades out of your feed. 0.5-1 SOL is
  a sane default on mainnet leaders
- slippage: 3-5% on calm mints, 10-15% when you copy fast wallets into thin
  curves; priority fee high/turbo when the network is congested, otherwise
  your copy lands two candles late
- per-leader multiplier: 1.0 for proven wallets, 0.2-0.5 while you test a
  new one
- keep "skip migrated curves" on unless you want entries into graduated
  coins: sells there go through PumpSwap and can slip more than on the curve
- copy sells proportional means a leader trimming 30% trims 30% of your
  bag; leader dumping everything dumps everything
- something looks wrong: set log level dbg in Config and read
  `logs/pumpcopy-*.log`, every rpc failure and tx signature is in there

## Known issues

- live execution and migrated-coin sells go through the companion SDK
  Solgrid.Pumpfun (published separately) — the bot repo references it as a
  sibling project on dev; release builds bundle it
- live mode books positions optimistically at send time; on restart they are
  reconstructed from chain, but cost basis of reconstructed bags is unknown
- public rpc websockets rate-limit hard; use a paid rpc if you track more
  than a few wallets

## Disclaimer

Memecoin trading on pump.fun is extremely high risk. Most tokens go to zero,
copy trading a profitable wallet does not make you profitable, and slippage,
mev and failed txs eat more than people expect. This software is automation,
not financial advice, and comes with no warranty of any kind — see the
license. You are the only person responsible for the keys you load into it
and the trades it sends with them. If you cannot afford to lose the money,
do not put it in the wallet file.

## License

MIT
