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
2. **Cash line** = (total entries − comp entries) ÷ 5, rounded down. Every entry counts, including re-entries. *Example: 52 entries with 2 comps gives 50 ÷ 5 = **10** paid places.*
3. A bowler **cashed** if they placed **and** either finished within the cash line **or** have place money entered on any of their entries. **Side-pot money does not count.** So a bowler you pay below the line still loses pins, and so does a winner in a tournament with fewer than 5 paid entries (where the cash line is 0).

### 4.2 Losing pins (bowlers who cashed)

| Best place | Bonus change |
|---|---|
| 1st | all pins removed (back to 0) |
| 2nd – 5th | −3 |
| 6th – 10th | −2 |
| 11th and below | −1 |

The result never goes below 0.

### 4.3 Gaining pins (bowlers who did not cash)

The app adds pins in **only one case**: a bowler gets **+1 pin when they reach their 3rd entry ever**. That means fewer than 3 finalized entries before this tournament, and 3 or more counting this one. They must also not have cashed in this tournament. The result is still capped at 5.

> Example: 1 earlier entry + 2 entries today = 3rd entry, so +1. 3 earlier entries + 1 today: no change.

**The app does not add pins for a run of entries without cashing.** That logic exists in the code but is switched off. See Note 1.

### 4.4 Worked example (singles, cash line 10)

| Bowler | Bonus in | Best place | Place money | Earlier entries / today | New bonus | Why |
|---|---|---|---|---|---|---|
| A | 4 | 1 | $300 | 40 / 2 | **0** | 1st: all removed |
| B | 5 | 3 (tie) | $150 | 25 / 1 | **2** | 2nd–5th: −3 |
| C | 1 | 8 | $60 | 12 / 1 | **0** | −2, but never below 0 |
| D | 2 | 13 | $25 | 9 / 1 | **1** | paid below the line, so cashed; 11th+: −1 |
| E | 0 | 20 | – | 1 / 2 | **1** | 3rd entry ever: +1 |
| F | 3 | 25 | – | 30 / 3 | **3** | no change |

### 4.5 Doubles

- Teams are ranked by combined score, and tied teams share a place. Cash line = number of teams ÷ 5, rounded down. **Comp entries are ignored** in doubles.
- A team cashed if it finished within the cash line or **either** partner has place money entered.
- Each partner loses **half the normal deduction, rounded up**, so they lose the larger half. The 3rd-entry +1 pin does **not** apply in doubles.

| Team place (bowler has 5 pins) | Singles result | Doubles result |
|---|---|---|
| 1st | 0 (−5) | **2** (−3) |
| 2nd – 5th | 2 (−3) | **3** (−2) |
| 6th – 10th | 3 (−2) | **4** (−1) |
| 11th + | 4 (−1) | **4** (−1) |

- You enter the **full team prize**. Each partner is credited with 50% of it.

### 4.6 2-Day championships and manual changes

- **2-Day championships:** no pins are added or removed automatically. You type each bowler's New Bonus, and the app keeps it between 0 and 5.
- You can correct a bowler's incoming bonus in the **Bonus** column on the Finalize screen, or on the member form, which also allows only 0–5. The change applies to all of that bowler's entries and updates New Bonus.

---

## Notes / questions for the client

1. **Pins for entries without cashing are switched off.** The code has an unused rule. It counts entries without cashing since the bowler's last cashing tournament, minus every 3 already rewarded. It gives +1 when this tournament brings that count to 3, or +2 when 4 entries today bring it to 6. Separately, 3 or more entries in one tournament always give +1. The Finalize screen never uses this rule. Today the only automatic gain is the 3rd-entry pin. **Should bowlers earn pins after a run of entries without cashing? If so, what exactly is the rule?**
2. **Negative handicap above 220.** A 230 average gets −9 pins per game. Some code comments assume 220+ bowlers get 0. **Should handicap stop at 0?**
3. **Doubles rounding.** The code rounds the half deduction *against* the bowler: 1st place with 5 pins keeps 2. One code comment says the opposite, that the bowler keeps more. **Which is correct?** The 3rd-entry pin also never applies in doubles, and comps are ignored in the doubles cash line. Please confirm both.
4. **Cash line vs. places paid.** The Results screen lets you choose how many places to pay. The bonus logic uses (entries − comps) ÷ 5, plus anyone you entered money for. They usually agree, but if you pay fewer places than the formula, bowlers inside the formula's line still lose pins.
5. **Saved "true average": fixed in December 2026.** The value saved at finalize (shown as "30 AVG" in history) used to pick the 30 earlier entries with the **most prize money** instead of the most recent ones. It also counted a dropped 3-out-of-4 game's pins and cut decimals instead of rounding. It now uses the same rules as the 30 Entry AVG column. Entries finalized before the fix keep their old figure until that tournament is finalized again. **Please confirm rounding (199.75 → 199.8) is what you want.**
6. **Removing a finalized entry** resets the member to their latest remaining entry. The average is reset to the average set after that tournament, but the handicap and bonus are reset to the values from before it. So the handicap may not match the average. Check these members after removing an entry.

---

## Appendix: where this lives in code (for the developer)

Paths are relative to `NineTapTour/`. Line numbers are as of this branch.

| Topic | Location |
|---|---|
| Handicap formula, cap 70, no floor | `NineTapTour.Core/Calculations/TournamentCalculations.cs:55-65` (tests `NineTapTourTests/CalculationsTest.cs:93-105`) |
| Entry handicap/bonus: member live vs. game snapshot | `TournamentCalculations.cs:75-92`; first snapshot at entry creation `NineTapTour.Core/Services/ScoresService.cs:410-421` |
| Deduction by place, clamp 0..5 | `TournamentCalculations.cs:163-214` |
| Cash line `(entries − comp) / 5` | `TournamentCalculations.cs:282-286`; singles use `NineTapTour/Forms/FrmFinalizeTournament.cs:454-457`; doubles (teams, comp = 0) `:751-753` |
| Place standings, ties, best entry only | `TournamentCalculations.cs:482-530`, `:617-652`; finalize use `FrmFinalizeTournament.cs:450-452, 513-526` |
| New Bonus (cashing test + 3rd-entry +1) | `NineTapTour.Core/Services/FinalizeCalculationService.cs:146-176`; wired up in `FrmFinalizeTournament.cs:954-996`; entry counts `:460-477`; money excluding side pots `:1023-1050`; tests `NineTapTourTests/Services/FinalizeCalculationServiceTests.cs:286-332` |
| Doubles half-rate | `FinalizeCalculationService.cs:213-229` (conflicting comments at 215-216 vs 223-224); team cashing `FrmFinalizeTournament.cs:1003-1010`; tests `NineTapTourTests/Characterization/FormInternalsCharacterizationTests.cs:16-34` |
| Unused loss-streak rule | `TournamentCalculations.cs:105-154` (`GetAdjustedBonusPins`, `AddToBonusPins`), `:223-263` (`DoesGetBonus`, `FindLastCashedTourneyIndex`); only callers are `CalculationsTest.cs:119-149` |
| 2-day manual New Bonus | `FrmFinalizeTournament.cs:143, 980-986, 1328-1343` |
| Scoring math (row totals, 3-of-4 drop) | `FinalizeCalculationService.cs:21-47, 103-144, 183-198`; Results screen `NineTapTour.Core/Services/WinnersService.cs:62-137` |
| 30 Entry AVG (grid) | `FinalizeCalculationService.cs:62-91`; `FrmFinalizeTournament.cs:479-511, 1147-1175`. Doubles passes `currentEntryCount: 2` (a game count, not an entry count) at `:704-706` |
| ADJ AVG default, copy to all entries, validation | `FrmFinalizeTournament.cs:614`, `:1274-1287`, `:1560-1614` |
| Finalize writes Member Average/Handicap/Bonus + game snapshots | `FrmFinalizeTournament.cs:1620-1755` (singles member update `:1713-1727`; doubles `:1671-1680`; doubles 50% prize `:1664-1668`) |
| Saved true average (`Game.LeagueAverage`) | `NineTapTour.Core/Repositories/FinalizeTempRepository.cs` `Get30GameAverage`, which reuses `FinalizeCalculationService.SumThirtyEntryHistory` / `ThirtyEntryAverage` (same as the grid); test `NineTapTour.IntegrationTests/ThirtyEntryAverageTests.cs` |
| Member form average/handicap/bonus | `NineTapTour/Forms/FrmMemberData.cs:505-515, 574-619` |
| Rollback on removing a finalized entry | `NineTapTour/Forms/FrmMemberScores.cs:1619-1634` |
| Single-member import sets Average/Handicap/Bonus from latest entry | `NineTapTour.Core/Import/MemberImportService.cs:52-63` |
| Report average (2 dp) | `NineTapTour.Core/Calculations/ReportCalculations.cs:132-142` |
