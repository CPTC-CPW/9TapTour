# How the 9-Tap Tour App Calculates Bonus Pins, Averages and Handicap

*For the tournament director. This describes what the app does today (December 2026). Where the app may not match the 9-Tap rules, the item is listed under **Notes / questions for the client** for you to confirm.*

---

## 1. How handicap and bonus pins add to a score

Every game that counts gets the bowler's **handicap + bonus pins** added to it.

> **Example:** Average 180, so handicap 36. Bonus pins 2. Games 170, 185, 160, 190.
> Scratch = 705. With handicap = 705 + 4 × (36 + 2) = **857**.
> In a **3-out-of-4** tournament the lowest game (160) is dropped: 545 + 3 × 38 = **659**.

- **3-out-of-4:** when all four games are bowled, the lowest one is left out automatically. If two games tie for lowest, the first of them is dropped. You can change which games count with the checkboxes on the Finalize screen.
- **3-game tournaments** use games 1–3. **Doubles:** each partner bowls 2 games, and the team score adds both partners' games plus each partner's handicap and bonus on each of their games.
- While a tournament is **open**, scores use the handicap and bonus currently on the member record, so an edit on the member form applies right away. At **finalize**, those values are saved with each entry and do not change after that.

---

## 2. Averages

The app keeps several figures called "average." Only the first one sets the handicap.

### 2.1 The member's Average (ADJ AVG): you set it

On the Finalize screen, each bowler's **ADJ AVG** is filled in with their current average. You can change it.

- Changing ADJ AVG on one entry changes it on all of that bowler's entries.
- A row can't be finalized unless **Director Check** is ticked and ADJ AVG is not 0. Rows that fail are outlined in red.
- When you finalize, the member's **Average becomes the ADJ AVG** and their **Handicap is recalculated from it** (section 3). The new handicap applies from the **next** tournament.
- **New bowlers:** their starting average is whatever you type on the member form. Imports don't use the "original average" in the old spreadsheet header. A blank average is saved as 0, which gives the maximum handicap of 70 until you enter a real average.

### 2.2 The "30 Entry AVG" column: a reference figure

This figure helps you choose ADJ AVG. **The app never copies it into the member's Average.**

**30 Entry AVG** = total pins in counted games ÷ number of counted games, over the bowler's **most recent 30 entries**. It is **rounded to 1 decimal**.

- The window counts **entries, not games**. One entry can have up to 4 games, so 30 entries can be up to 120 games.
- This tournament's entries are counted first. The rest of the 30 come from earlier **finalized** entries, newest first.
- Only games with a ticked checkbox count, so a dropped 3-out-of-4 game is left out. An entry with no counted games is skipped and doesn't use up one of the 30.

> **Example:** One entry today: 210 + 190 + 200 + 180 = 780 pins in 4 games. The previous 29 entries had 22,040 pins in 116 games.
> (780 + 22,040) ÷ 120 = 190.17, shown as **190.2**.

### 2.3 Other averages you will see

| Where | What it is |
|---|---|
| **Entry AVG** (Finalize grid) | That entry's counted pins ÷ counted games, with the decimals dropped (605 ÷ 3 shows **201**). |
| **30 AVG** in member history / "30 Game Avg" on the member form | A "true average" saved with each entry at finalize, worked out exactly like the 30 Entry AVG in 2.2. Entries finalized before the December 2026 fix may show an older, less accurate figure. See Note 5. |
| **Reports** (Tour report, member stats) | Total counted pins ÷ total counted games over the report's date range, rounded to 2 decimals. |

---

## 3. Handicap

**Handicap = 90% of (220 − Average)**. Fractions are dropped and the result is never more than **70**.

| Average | 130 | 150 | 170 | 180 | 200 | 207 | 215 | 220 | 221 | 230 |
|---|---|---|---|---|---|---|---|---|---|---|
| Handicap | 70 (81, capped) | 63 | 45 | 36 | 18 | 11 | 4 | 0 | 0 | **−9** |

The app recalculates the handicap whenever the member form is saved and whenever a tournament is finalized (using ADJ AVG). Averages above 220 give a **negative** handicap. See Note 2.

---

## 4. Bonus pins

A bowler always has **between 0 and 5** bonus pins. The New Bonus column on the Finalize screen shows what the bowler will have after this tournament. Finalizing saves it to the member record.

### 4.1 Who "cashed"?

1. **Places:** each bowler is ranked by their **best entry only**. Their other entries get no place. Tied scores share a place, and the next place is skipped (1, 2, 2, 4…).
2. A bowler **cashed** only if they placed **and** have place money entered on any of their entries. **Side-pot money does not count.** A bowler who finishes high but is not paid keeps their pins.

### 4.2 Losing pins (bowlers who cashed)

| Best place | Bonus change |
|---|---|
| 1st | all pins removed (back to 0) |
| 2nd – 5th | −3 |
| 6th – 10th | −2 |
| 11th and below | −1 |

The result never goes below 0.

### 4.3 Gaining pins (bowlers who did not cash)

A bowler earns **+1 pin on every 3rd entry in a row without cashing**, counted from their last cash. A brand-new bowler counts from their first entry, so their 3rd entry ever earns the first pin. The pin is earned on that 3rd entry and used from the bowler's **next** tournament. The count then starts again, so the 6th, 9th, 12th… non-cashing entries each earn another pin. The result is still capped at 5.

- Every entry counts, including several entries in one tournament. A bowler 2 entries into a run who bowls 4 entries today reaches 6 in a row and earns **+2**.
- Cashing removes pins as in 4.2, earns nothing, and starts the count again at 0.
- This matches the old spreadsheets: replaying the imported history with this rule gives the recorded bonus for about 9 of every 10 non-cashing tournaments.

### 4.4 Worked example (singles)

"In a row" is the number of non-cashing entries since the bowler last cashed, before today.

| Bowler | Bonus in | Best place | Place money | In a row / entries today | New bonus | Why |
|---|---|---|---|---|---|---|
| A | 4 | 1 | $300 | 7 / 2 | **0** | 1st: all removed |
| B | 5 | 3 (tie) | $150 | 2 / 1 | **2** | 2nd–5th: −3 |
| C | 1 | 8 | $60 | 0 / 1 | **0** | −2, but never below 0 |
| D | 2 | 13 | $25 | 4 / 1 | **1** | 11th+: −1 |
| E | 3 | 6 | – | 4 / 1 | **3** | placed but not paid: keeps pins; 5th in a row, no pin yet |
| F | 0 | 20 | – | 2 / 1 | **1** | 3rd entry ever: +1 |
| G | 2 | 25 | – | 2 / 4 | **4** | reaches 6 in a row: +2 |

### 4.5 Doubles

- Teams are ranked by combined score, and tied teams share a place.
- A team cashed only if **either** partner has place money entered.
- Each partner loses **half the normal deduction, rounded up**, so they lose the larger half.
- **Non-cashing doubles entries earn pins exactly like singles.** Each one counts as a full entry toward the run in 4.3, which also carries across singles, doubles and 2-day tournaments. A doubles cash ends the run.

| Team place (bowler has 5 pins) | Singles result | Doubles result |
|---|---|---|
| 1st | 0 (−5) | **2** (−3) |
| 2nd – 5th | 2 (−3) | **3** (−2) |
| 6th – 10th | 3 (−2) | **4** (−1) |
| 11th + | 4 (−1) | **4** (−1) |

- You enter the **full team prize**. Each partner is credited with 50% of it.

### 4.6 2-Day championships and manual changes

- **2-Day championships** follow the singles rules. Each bowler's place is the first place of their group on the Results screen, so everyone paid in the "5–8" group loses pins as 5th place (−3).
- You can correct a bowler's incoming bonus in the **Bonus** column on the Finalize screen, or on the member form, which also allows only 0–5. The change applies to all of that bowler's entries and updates New Bonus.

---

## Notes / questions for the client

1. **Doubles pins: confirmed.** Non-cashing doubles entries earn pins the same as singles, with no half-rate adjustment. Only the deduction for cashing is halved.
2. **Negative handicap above 220: confirmed.** A 230 average gets −9 pins per game, and that is subtracted.
3. **Doubles deduction rounding: confirmed.** 1st place with 5 pins keeps 2 (loses the larger half).
4. **2-day group places: confirmed for now.** A 2-day bowler loses pins by the first place of their group.
5. **Saved "true average": fixed in December 2026.** The value saved at finalize (shown as "30 AVG" in history) used to pick the 30 earlier entries with the **most prize money** instead of the most recent ones. It also counted a dropped 3-out-of-4 game's pins and cut decimals instead of rounding. It now uses the same rules as the 30 Entry AVG column. Entries finalized before the fix keep their old figure until that tournament is finalized again. Rounding (199.75 → 199.8) is confirmed.
6. **Removing a finalized entry: fixed in December 2026.** Each entry now saves the bowler's average, handicap and bonus going into the tournament. These are the member-form values the entry was scored with, including any change you made during the tournament. When you remove a finalized entry, the app does the following:
   - If the bowler still has other entries in that tournament, nothing changes.
   - If a later tournament has been finalized for the bowler, nothing changes. Their member record already reflects that later tournament.
   - Otherwise, their average, handicap and bonus go back to the values they went into the removed tournament with.

   *Example: average 180 → 190 at tournament A, 190 → 195 at B, then B is removed: average 190, handicap 27, and the bonus they bowled B with.* Before this fix, the handicap and bonus went back one tournament too far. Entries finalized before the fix did not save an average, so for them the average comes from the previous tournament's ADJ AVG.

---

## Appendix: where this lives in code (for the developer)

Paths are relative to `NineTapTour/`. Line numbers are as of this branch.

| Topic | Location |
|---|---|
| Handicap formula, cap 70, no floor | `NineTapTour.Core/Calculations/TournamentCalculations.cs:55-65` (tests `NineTapTourTests/CalculationsTest.cs:93-105`) |
| Entry handicap/bonus: member live vs. game snapshot | `TournamentCalculations.cs:75-92`; first snapshot at entry creation `NineTapTour.Core/Services/ScoresService.cs:410-421` |
| Deduction by place, clamp 0..5 | `TournamentCalculations.cs:163-214` |
| Cash line `(entries − comp) / 5` | `TournamentCalculations.cs:282-286`; no longer used for bonus pins (only paid bowlers cash) |
| Place standings, ties, best entry only | `TournamentCalculations.cs:482-530`, `:617-652`; finalize use `FrmFinalizeTournament.cs` `LoadTournamentGrid` |
| New Bonus (paid = cashed, +1 per 3rd non-cashing entry) | `NineTapTour.Core/Services/FinalizeCalculationService.cs:161-210` (`ComputeBonusPreview`, `PinsEarnedForNonCashingEntries`, `CountNonCashingStreak`); wired up in `FrmFinalizeTournament.cs:933-963`; run in a row `LoadNonCashingStreaks` (singles, doubles and 2-day entries all count); doubles `ComputeDoublesBonus`; money excluding side pots `ComputeMemberMoneyWon`; tests `NineTapTourTests/Services/FinalizeCalculationServiceTests.cs:286-345` |
| Doubles half-rate | `FinalizeCalculationService.cs` `ComputeHalfRateBonus`; team cashing (money only) `FrmFinalizeTournament.cs:970`; tests `NineTapTourTests/Characterization/FormInternalsCharacterizationTests.cs:16-34` |
| Older unused loss-streak code | `TournamentCalculations.cs:105-154` (`GetAdjustedBonusPins`, `AddToBonusPins`), `:223-263`; only callers are `CalculationsTest.cs:119-149`. Superseded by `PinsEarnedForNonCashingEntries` |
| 2-day placing | Group start stored as `PlaceStanding` by `FrmTournamentResults`; used as the placing in `FrmFinalizeTournament.cs` `LoadTournamentGrid` |
| Scoring math (row totals, 3-of-4 drop) | `FinalizeCalculationService.cs:21-47, 103-144, 183-198`; Results screen `NineTapTour.Core/Services/WinnersService.cs:62-137` |
| 30 Entry AVG (grid) | `FinalizeCalculationService.cs:62-91`; `FrmFinalizeTournament.cs:479-511, 1147-1175`. Doubles passes `currentEntryCount: 2` (a game count, not an entry count) at `:704-706` |
| ADJ AVG default, copy to all entries, validation | `FrmFinalizeTournament.cs:614`, `:1274-1287`, `:1560-1614` |
| Finalize writes Member Average/Handicap/Bonus + game snapshots | `FrmFinalizeTournament.cs:1620-1755` (singles member update `:1713-1727`; doubles `:1671-1680`; doubles 50% prize `:1664-1668`) |
| Saved true average (`Game.LeagueAverage`) | `NineTapTour.Core/Repositories/FinalizeTempRepository.cs` `Get30GameAverage`, which reuses `FinalizeCalculationService.SumThirtyEntryHistory` / `ThirtyEntryAverage` (same as the grid); test `NineTapTour.IntegrationTests/ThirtyEntryAverageTests.cs` |
| Member form average/handicap/bonus | `NineTapTour/Forms/FrmMemberData.cs:505-515, 574-619` |
| Rollback on removing a finalized entry | `NineTapTour.Core/Services/EntryRemovalService.cs`, called from `NineTapTour/Forms/FrmMemberScores.cs` `RemoveParticipantFromTournament`; starting values saved on `Game.StartingAverage`/`Handicap`/`Bonus` by `ScoresService.SaveScoreEntry`, `ParticipantRepository` and the first finalize; tests `NineTapTour.IntegrationTests/EntryRemovalServiceTests.cs` |
| Single-member import sets Average/Handicap/Bonus from latest entry | `NineTapTour.Core/Import/MemberImportService.cs:52-63` |
| Report average (2 dp) | `NineTapTour.Core/Calculations/ReportCalculations.cs:132-142` |
