# Changelog

## 0.2.1

- Exposed FIDE values on player profiles and stats, plus tactics highs and lows and daily and best Puzzle Rush results on stats.
- Preserved numeric zeroes, empty result objects and missing fields separately. Added usage examples and offline tests.

## 0.2.0

- Added fifteen read-only methods covering the remaining production requests in the Chess.com Postman collection.
- Added typed Daily games and action lists, player memberships, title lists, clubs, tournaments, team matches and country data.
- Added XML documentation and offline tests for routing, response fields, validation, cancellation and cache isolation.

## 0.1.1

- Honor cache freshness, CDN age and conditional responses. Bound retained data across all cached endpoints.
- Share rate-limit pauses across clients and keep fresh local data available during a pause.
- Distinguish missing and permanently unavailable resources in the Editor.
- Document and test native header handling, redirect limits and HTTP version negotiation.

## 0.1.0

- Added public player profiles, ratings, game archives, monthly PGN and puzzle data.
- Added the Player Explorer window and an importable runtime ratings sample.
- Added cancellation, serial requests, cache validation, rate-limit handling and offline Edit Mode tests.
