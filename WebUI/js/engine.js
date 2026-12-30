/**
 * SpeedMahjong Core Engine (JavaScript 1:1 Mirror of UnityScripts/Core/*.cs)
 * Strategic 4-Tile (5-Tile Win) 100-Tile (2 Suits + 7 Honors) Hong Kong Mini-Mahjong
 */
(function (global) {
  'use strict';

  const TileSuit = { None: 0, Bamboo: 1, Dots: 2 };

  const TileKind = {
    Bamboo1: 0, Bamboo2: 1, Bamboo3: 2, Bamboo4: 3, Bamboo5: 4,
    Bamboo6: 5, Bamboo7: 6, Bamboo8: 7, Bamboo9: 8,
    Dot1: 9, Dot2: 10, Dot3: 11, Dot4: 12, Dot5: 13,
    Dot6: 14, Dot7: 15, Dot8: 16, Dot9: 17,
    East: 18, South: 19, West: 20, North: 21,
    RedDragon: 22, GreenDragon: 23, WhiteDragon: 24
  };

  const SeatWind = { East: 0, South: 1, West: 2, North: 3 };
  const SwapDirection = { Left: 0, Across: 1, Right: 2 };
  const GamePhase = { Idle: 0, PreTurnSwap: 1, PlayerTurn: 2, ClaimWindow: 3, RoundOver: 4 };
  const MeldType = { Chow: 0, Pung: 1 };
  const ClaimActionType = { Pass: 0, Chow: 1, Pung: 2, Win: 3 };

  const DISTINCT_KIND_COUNT = 25;
  const COPIES_PER_KIND = 4;

  const CN_NAMES = [
    '一索', '二索', '三索', '四索', '五索', '六索', '七索', '八索', '九索',
    '一筒', '二筒', '三筒', '四筒', '五筒', '六筒', '七筒', '八筒', '九筒',
    '東', '南', '西', '北', '中', '發', '白'
  ];
  const EN_NAMES = [
    '1B', '2B', '3B', '4B', '5B', '6B', '7B', '8B', '9B',
    '1D', '2D', '3D', '4D', '5D', '6D', '7D', '8D', '9D',
    'E', 'S', 'W', 'N', 'RD', 'GD', 'WD'
  ];
  const WIND_CN = ['東', '南', '西', '北'];
  const WIND_EN = ['East', 'South', 'West', 'North'];
  const SWAP_DIR_LABEL = [
    { cn: '傳向左家', en: 'Pass Left' },
    { cn: '傳向對家', en: 'Pass Across' },
    { cn: '傳向右家', en: 'Pass Right' }
  ];

  const TileCatalog = {
    DistinctKindCount: DISTINCT_KIND_COUNT,
    CopiesPerKind: COPIES_PER_KIND,
    TotalDeckSize: DISTINCT_KIND_COUNT * COPIES_PER_KIND, // 100 tiles

    getSuit(kind) {
      if (kind >= 0 && kind <= 8) return TileSuit.Bamboo;
      if (kind >= 9 && kind <= 17) return TileSuit.Dots;
      return TileSuit.None;
    },
    getSuitStartIndex(suit) {
      if (suit === TileSuit.Bamboo) return 0;
      if (suit === TileSuit.Dots) return 9;
      return -1;
    },
    suitAndRankToKind(suit, rank) {
      return this.getSuitStartIndex(suit) + rank - 1;
    },
    isSuit(kind) { return kind >= 0 && kind <= 17; },
    isHonor(kind) { return kind >= 18 && kind <= 24; },
    isWind(kind) { return kind >= 18 && kind <= 21; },
    isDragon(kind) { return kind >= 22 && kind <= 24; },
    suitRank(kind) {
      if (kind >= 0 && kind <= 8) return kind + 1;
      if (kind >= 9 && kind <= 17) return kind - 9 + 1;
      return 0;
    },
    isTerminal(kind) { return kind === 0 || kind === 8 || kind === 9 || kind === 17; },
    isTerminalOrHonor(kind) { return this.isTerminal(kind) || this.isHonor(kind); },
    windToTileKind(wind) { return 18 + wind; },
    getWindChinese(wind) { return WIND_CN[wind]; },
    getWindEnglish(wind) { return WIND_EN[wind]; },
    getChineseName(kind) { return CN_NAMES[kind] || '?'; },
    getShortEnglishName(kind) { return EN_NAMES[kind] || '?'; },
    getSuitChinese(suit) { return suit === TileSuit.Bamboo ? '索' : (suit === TileSuit.Dots ? '筒' : ''); },
    getSwapDirectionLabel(dir) { return SWAP_DIR_LABEL[dir] || SWAP_DIR_LABEL[0]; },

    createStandardDeck() {
      const deck = [];
      let id = 0;
      for (let k = 0; k < DISTINCT_KIND_COUNT; k++) {
        for (let c = 0; c < COPIES_PER_KIND; c++) {
          deck.push({ id: id++, kind: k });
        }
      }
      return deck;
    },

    sortTiles(tiles) {
      return tiles.sort((a, b) => (a.kind !== b.kind ? a.kind - b.kind : a.id - b.id));
    }
  };

  class GameConfig {
    constructor(overrides) {
      this.startingScore = 100;
      this.handSize = 4;
      this.deadWallSize = 8;
      this.minimumRealFaan = 2;
      this.maximumFaan = 8;
      this.readyBonusPerPair = 1;
      this.enablePreTurnSwap = true;
      this.enableFuriten = true;
      this.enablePassLock = true;
      this.enableBonusTile = true;
      this.discardPayoutByFaan = [0, 0, 4, 6, 10, 14, 18, 24, 30];
      if (overrides) Object.assign(this, overrides);
    }

    getDiscardPayout(totalFaan) {
      const clamped = Math.max(0, Math.min(this.maximumFaan, Math.min(totalFaan, this.discardPayoutByFaan.length - 1)));
      return this.discardPayoutByFaan[clamped];
    }

    getSelfDrawPerOpponentPayout(totalFaan) {
      return Math.floor(this.getDiscardPayout(totalFaan) / 2);
    }

    getSwapDirectionForRound(roundNumber) {
      return (((roundNumber - 1) % 3) + 3) % 3;
    }

    getSwapTargetSeat(fromSeat, dir) {
      if (dir === SwapDirection.Left) return (fromSeat + 3) % 4;
      if (dir === SwapDirection.Across) return (fromSeat + 2) % 4;
      return (fromSeat + 1) % 4;
    }
  }

  function createRng(seed) {
    if (seed == null) return Math.random;
    let a = seed >>> 0;
    return function () {
      a |= 0;
      a = (a + 0x6D2B79F5) | 0;
      let t = Math.imul(a ^ (a >>> 15), 1 | a);
      t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }

  function makeEmptyEval() {
    return {
      isComplete: false,
      meetsMinimumFaan: false,
      realFaan: 0,
      bonusFaan: 0,
      totalFaan: 0,
      winningMeld: null,
      winningPair: [],
      breakdown: []
    };
  }

  const ScoringEngine = {
    tryBuildMeld(threeTiles) {
      if (threeTiles.length !== 3) return null;
      const s = TileCatalog.sortTiles(threeTiles.slice());
      if (s[0].kind === s[1].kind && s[1].kind === s[2].kind) {
        return { type: MeldType.Pung, tiles: s, isExposed: false, claimedFromSeat: -1 };
      }
      const suit = TileCatalog.getSuit(s[0].kind);
      if (suit !== TileSuit.None && TileCatalog.getSuit(s[1].kind) === suit && TileCatalog.getSuit(s[2].kind) === suit) {
        const r0 = TileCatalog.suitRank(s[0].kind);
        const r1 = TileCatalog.suitRank(s[1].kind);
        const r2 = TileCatalog.suitRank(s[2].kind);
        if (r1 === r0 + 1 && r2 === r1 + 1) {
          return { type: MeldType.Chow, tiles: s, isExposed: false, claimedFromSeat: -1 };
        }
      }
      return null;
    },

    scoreDecomposition(meld, pair, seatWind, bonusTileKind, isSelfDraw, isLastTile, config) {
      const ev = makeEmptyEval();
      ev.isComplete = true;
      ev.winningMeld = meld;
      ev.winningPair = pair;

      const allFive = meld.tiles.concat(pair);
      let realFaan = 0;

      if (meld.type === MeldType.Pung) {
        ev.breakdown.push({ code: 'TRIPLET', en: 'Triplet Hand', cn: '對對糊', faan: 1, isBonus: false });
        realFaan += 1;
      }

      let hasBamboo = false, hasDots = false, hasHonors = false;
      let allTerminals = true, allTermOrHonor = true;
      for (const t of allFive) {
        const st = TileCatalog.getSuit(t.kind);
        if (st === TileSuit.Bamboo) hasBamboo = true;
        else if (st === TileSuit.Dots) hasDots = true;
        else hasHonors = true;

        if (!TileCatalog.isTerminal(t.kind)) allTerminals = false;
        if (!TileCatalog.isTerminalOrHonor(t.kind)) allTermOrHonor = false;
      }

      const allHonors = hasHonors && !hasBamboo && !hasDots;
      const singleSuitOnly = !hasHonors && (hasBamboo !== hasDots);
      const halfFlush = hasHonors && (hasBamboo !== hasDots);

      if (allTerminals) {
        ev.breakdown.push({ code: 'PURE_TERMINALS', en: 'Pure Terminals', cn: '清幺九', faan: 5, isBonus: false });
        realFaan += 5;
      } else if (allHonors) {
        ev.breakdown.push({ code: 'ALL_HONORS', en: 'All Honors', cn: '字一色', faan: 5, isBonus: false });
        realFaan += 5;
      } else if (singleSuitOnly) {
        ev.breakdown.push({ code: 'PURE_SUIT', en: 'Full Flush', cn: '清一色', faan: 3, isBonus: false });
        realFaan += 3;
      } else if (allTermOrHonor) {
        ev.breakdown.push({ code: 'MIXED_TERMINALS', en: 'Mixed Terminals', cn: '花幺九', faan: 3, isBonus: false });
        realFaan += 3;
      } else if (halfFlush) {
        ev.breakdown.push({ code: 'HALF_FLUSH', en: 'Half Flush', cn: '混一色', faan: 1, isBonus: false });
        realFaan += 1;
      }

      if (meld.type === MeldType.Pung) {
        const mk = meld.tiles[0].kind;
        if (TileCatalog.isDragon(mk)) {
          ev.breakdown.push({ code: 'DRAGON', en: 'Dragon Pung', cn: '三元牌', faan: 1, isBonus: false });
          realFaan += 1;
        } else if (mk === TileCatalog.windToTileKind(seatWind)) {
          ev.breakdown.push({ code: 'SEAT_WIND', en: 'Seat Wind Pung', cn: '門風', faan: 1, isBonus: false });
          realFaan += 1;
        }
      }

      if (!meld.isExposed) {
        ev.breakdown.push({ code: 'CONCEALED', en: 'Fully Concealed', cn: '門前清', faan: 1, isBonus: false });
        realFaan += 1;
      }
      if (isSelfDraw) {
        ev.breakdown.push({ code: 'SELF_DRAW', en: 'Self-Draw', cn: '自摸', faan: 1, isBonus: false });
        realFaan += 1;
      }
      if (isLastTile) {
        ev.breakdown.push({ code: 'LAST_TILE', en: 'Last Tile Win', cn: '海底撈月', faan: 1, isBonus: false });
        realFaan += 1;
      }

      ev.realFaan = realFaan;
      ev.meetsMinimumFaan = realFaan >= config.minimumRealFaan;

      let bonusCount = 0;
      if (config.enableBonusTile) {
        for (const t of allFive) {
          if (t.kind === bonusTileKind) bonusCount++;
        }
      }
      if (bonusCount > 0) {
        ev.breakdown.push({ code: 'BONUS_TILE', en: 'Bonus Tile', cn: '寶牌', faan: bonusCount, isBonus: true });
      }
      ev.bonusFaan = bonusCount;
      const rawTotal = realFaan + (ev.meetsMinimumFaan ? bonusCount : 0);
      ev.totalFaan = Math.min(config.maximumFaan, rawTotal);
      return ev;
    },

    evaluateHand(handTiles, exposedMeld, seatWind, bonusTileKind, isSelfDraw, isLastTile, config) {
      let best = makeEmptyEval();

      if (exposedMeld) {
        if (handTiles.length !== 2 || handTiles[0].kind !== handTiles[1].kind) return best;
        return this.scoreDecomposition(exposedMeld, handTiles.slice(), seatWind, bonusTileKind, isSelfDraw, isLastTile, config);
      }

      if (handTiles.length !== 5) return best;
      const sorted = TileCatalog.sortTiles(handTiles.slice());

      for (let i = 0; i < 5; i++) {
        for (let j = i + 1; j < 5; j++) {
          if (sorted[i].kind !== sorted[j].kind) continue;
          const rem = [];
          for (let k = 0; k < 5; k++) if (k !== i && k !== j) rem.push(sorted[k]);
          const meld = this.tryBuildMeld(rem);
          if (!meld) continue;
          const cand = this.scoreDecomposition(meld, [sorted[i], sorted[j]], seatWind, bonusTileKind, isSelfDraw, isLastTile, config);
          if (
            !best.isComplete ||
            (cand.meetsMinimumFaan && !best.meetsMinimumFaan) ||
            (cand.meetsMinimumFaan === best.meetsMinimumFaan && cand.totalFaan > best.totalFaan) ||
            (cand.totalFaan === best.totalFaan && cand.realFaan > best.realFaan)
          ) {
            best = cand;
          }
        }
      }
      return best;
    },

    evaluateWithExtraTile(currentHand, exposedMeld, extraTile, seatWind, bonusTileKind, isSelfDraw, isLastTile, config) {
      return this.evaluateHand(currentHand.concat([extraTile]), exposedMeld, seatWind, bonusTileKind, isSelfDraw, isLastTile, config);
    },

    getWinningWaits(player, bonusTileKind, checkAsSelfDraw, isLastTile, config) {
      const waits = [];
      const expected = player.exposedMeld ? 1 : 4;
      if (player.hand.length !== expected) return waits;
      for (let k = 0; k < DISTINCT_KIND_COUNT; k++) {
        const ev = this.evaluateWithExtraTile(player.hand, player.exposedMeld, { id: -100 - k, kind: k }, player.wind, bonusTileKind, checkAsSelfDraw, isLastTile, config);
        if (ev.isComplete && ev.meetsMinimumFaan) waits.push(k);
      }
      return waits;
    },

    isFuriten(player, bonusTileKind, isLastTile, config) {
      if (!config.enableFuriten) return false;
      const discardWaits = this.getWinningWaits(player, bonusTileKind, false, isLastTile, config);
      return discardWaits.some(w => player.discards.some(d => d.kind === w));
    },

    isReady(player, bonusTileKind, config) {
      return this.getWinningWaits(player, bonusTileKind, true, false, config).length > 0;
    }
  };

  const BotAI = {
    chooseSwapTileId(self, recipientWind, bonusTileKind, config) {
      if (self.hand.length === 0) return -1;
      let bestId = self.hand[0].id;
      let bestScore = -Infinity;

      for (let i = 0; i < self.hand.length; i++) {
        const cand = self.hand[i];
        const rem = self.hand.filter((_, j) => j !== i);
        const keepVal = this.evalThreeTileShape(rem, self.wind, bonusTileKind);

        let giftRisk = 0;
        if (config.enableBonusTile && cand.kind === bonusTileKind) giftRisk += 4.0;
        if (TileCatalog.isDragon(cand.kind)) giftRisk += 2.2;
        if (cand.kind === TileCatalog.windToTileKind(recipientWind)) giftRisk += 2.5;
        if (TileCatalog.isSuit(cand.kind) && TileCatalog.suitRank(cand.kind) >= 3 && TileCatalog.suitRank(cand.kind) <= 7) giftRisk += 0.6;

        const score = keepVal - giftRisk;
        if (score > bestScore) { bestScore = score; bestId = cand.id; }
      }
      return bestId;
    },

    chooseDiscardTileId(controller, seatIndex) {
      const self = controller.players[seatIndex];
      if (self.hand.length === 0) return -1;

      const visible = this.countVisible(controller, seatIndex);
      const anyDanger = controller.players.some((p, s) => s !== seatIndex && p.exposedMeld != null);

      let bestId = self.hand[0].id;
      let bestScore = -Infinity;

      for (let i = 0; i < self.hand.length; i++) {
        const cand = self.hand[i];
        const rem = self.hand.filter((_, j) => j !== i);
        let score = this.evalRemaining(self, rem, cand, controller.bonusTile.kind, visible, controller.config);
        const safety = this.evalSafety(controller, seatIndex, cand, visible);
        score += (anyDanger || controller.liveWallCount <= 16) ? safety * 2.2 : safety * 0.4;

        if (score > bestScore) { bestScore = score; bestId = cand.id; }
      }
      return bestId;
    },

    chooseClaimAction(controller, seatIndex, options) {
      const winOpt = options.find(o => o.action === ClaimActionType.Win);
      if (winOpt) return winOpt;

      const self = controller.players[seatIndex];
      const visible = this.countVisible(controller, seatIndex);
      let bestOpt = null;
      let bestVal = 0;

      for (const opt of options) {
        if (opt.action !== ClaimActionType.Pung && opt.action !== ClaimActionType.Chow) continue;
        const val = this.evalClaim(controller, self, opt, visible);
        if (val > bestVal) { bestVal = val; bestOpt = opt; }
      }
      return (bestOpt && bestVal >= 4.5) ? bestOpt : { action: ClaimActionType.Pass, consumedHandTileIds: [] };
    },

    evalClaim(controller, self, opt, visible) {
      const discarded = controller.pendingDiscard.discardedTile;
      const meldTiles = [discarded];
      const leftover = [];
      for (const t of self.hand) {
        if (opt.consumedHandTileIds.includes(t.id)) meldTiles.push(t);
        else leftover.push(t);
      }
      if (meldTiles.length !== 3 || leftover.length !== 2) return -10;
      const simMeld = {
        type: opt.action === ClaimActionType.Pung ? MeldType.Pung : MeldType.Chow,
        tiles: TileCatalog.sortTiles(meldTiles),
        isExposed: true,
        claimedFromSeat: controller.pendingDiscard.discarderSeat
      };

      let bestWait = -10;
      for (const kept of leftover) {
        const ev = ScoringEngine.evaluateHand([kept, { id: -500, kind: kept.kind }], simMeld, self.wind, controller.bonusTile.kind, false, false, controller.config);
        if (!ev.isComplete || !ev.meetsMinimumFaan) continue;
        if (controller.config.enableFuriten && self.discards.some(d => d.kind === kept.kind)) continue;
        const remCopies = 4 - visible[kept.kind];
        if (remCopies <= 0) continue;
        const val = ev.totalFaan * 2.0 + remCopies * 1.6;
        if (val > bestWait) bestWait = val;
      }
      return bestWait;
    },

    evalRemaining(self, rem, discarded, bonusKind, visible, config) {
      const sim = {
        seatIndex: self.seatIndex,
        wind: self.wind,
        hand: rem,
        exposedMeld: self.exposedMeld,
        discards: self.discards.concat([discarded])
      };
      const discardWaits = ScoringEngine.getWinningWaits(sim, bonusKind, false, false, config);
      const selfWaits = ScoringEngine.getWinningWaits(sim, bonusKind, true, false, config);
      const furiten = ScoringEngine.isFuriten(sim, bonusKind, false, config);

      let score = 0;
      if (discardWaits.length > 0) {
        let liveOuts = 0, maxFaan = 0;
        for (const w of discardWaits) {
          let left = 4 - visible[w] - (w === discarded.kind ? 1 : 0);
          if (left > 0) liveOuts += left;
          const ev = ScoringEngine.evaluateWithExtraTile(rem, self.exposedMeld, { id: -200, kind: w }, self.wind, bonusKind, false, false, config);
          if (ev.totalFaan > maxFaan) maxFaan = ev.totalFaan;
        }
        score += 20 + liveOuts * 2.8 + maxFaan * 2.0;
        if (furiten) score -= 9.0;
      } else if (selfWaits.length > 0) {
        let liveOuts = 0;
        for (const w of selfWaits) {
          let left = 4 - visible[w] - (w === discarded.kind ? 1 : 0);
          if (left > 0) liveOuts += left;
        }
        score += 11 + liveOuts * 1.6;
      } else if (self.exposedMeld && rem.length === 1) {
        const kept = rem[0];
        const meldSuit = TileCatalog.getSuit(self.exposedMeld.tiles[0].kind);
        score += (4 - visible[kept.kind]) * 0.5;
        if (meldSuit !== TileSuit.None && TileCatalog.getSuit(kept.kind) === meldSuit) score += 3.0;
        else if (meldSuit === TileSuit.None && TileCatalog.isHonor(kept.kind)) score += 3.5;
      } else {
        score += this.evalFourTileShape(rem, self.wind, bonusKind, visible);
      }

      if (config.enableBonusTile) {
        for (const t of rem) if (t.kind === bonusKind) score += 1.2;
      }
      return score;
    },

    scoreSuitConnectors(counts, suitStart, includeFullSeq) {
      let s = 0;
      if (includeFullSeq) {
        for (let r = 0; r < 7; r++) {
          if (counts[suitStart + r] > 0 && counts[suitStart + r + 1] > 0 && counts[suitStart + r + 2] > 0) s += 7.5;
        }
      }
      for (let r = 0; r < 8; r++) {
        if (counts[suitStart + r] > 0 && counts[suitStart + r + 1] > 0) {
          const openEnded = r > 0 && r < 7;
          s += includeFullSeq ? (openEnded ? 3.2 : 1.8) : 2.6;
        }
      }
      for (let r = 0; r < 7; r++) {
        if (counts[suitStart + r] > 0 && counts[suitStart + r + 2] > 0) s += includeFullSeq ? 1.5 : 1.3;
      }
      return s;
    },

    evalThreeTileShape(tiles, wind, bonusKind) {
      let score = 0;
      const counts = new Array(DISTINCT_KIND_COUNT).fill(0);
      let bambooCount = 0, dotsCount = 0, honorCount = 0;
      for (const t of tiles) {
        counts[t.kind]++;
        const st = TileCatalog.getSuit(t.kind);
        if (st === TileSuit.Bamboo) bambooCount++;
        else if (st === TileSuit.Dots) dotsCount++;
        else honorCount++;
        if (t.kind === bonusKind) score += 1.5;
      }
      const s = TileCatalog.sortTiles(tiles.slice());
      if (s.length === 3) {
        if (s[0].kind === s[1].kind && s[1].kind === s[2].kind) {
          score += 10;
          if (TileCatalog.isDragon(s[0].kind) || s[0].kind === TileCatalog.windToTileKind(wind)) score += 3;
        } else {
          const suit = TileCatalog.getSuit(s[0].kind);
          if (suit !== TileSuit.None && TileCatalog.getSuit(s[1].kind) === suit && TileCatalog.getSuit(s[2].kind) === suit &&
              TileCatalog.suitRank(s[1].kind) === TileCatalog.suitRank(s[0].kind) + 1 &&
              TileCatalog.suitRank(s[2].kind) === TileCatalog.suitRank(s[1].kind) + 1) {
            score += 8.5;
          }
        }
      }
      for (let k = 0; k < DISTINCT_KIND_COUNT; k++) {
        if (counts[k] === 2) {
          score += 4;
          if (TileCatalog.isDragon(k) || k === TileCatalog.windToTileKind(wind)) score += 2;
        }
      }
      score += this.scoreSuitConnectors(counts, 0, false);
      score += this.scoreSuitConnectors(counts, 9, false);

      if (bambooCount === 3 || dotsCount === 3) score += 3.5;
      else if ((bambooCount > 0 && dotsCount === 0) || (dotsCount > 0 && bambooCount === 0)) score += 1.6;
      if (honorCount === 3) score += 4.0;
      return score;
    },

    evalFourTileShape(tiles, wind, bonusKind, visible) {
      let score = 0;
      const counts = new Array(DISTINCT_KIND_COUNT).fill(0);
      let bambooCount = 0, dotsCount = 0, honorCount = 0, termOrHonor = 0;
      for (const t of tiles) {
        counts[t.kind]++;
        const st = TileCatalog.getSuit(t.kind);
        if (st === TileSuit.Bamboo) bambooCount++;
        else if (st === TileSuit.Dots) dotsCount++;
        else honorCount++;
        if (TileCatalog.isTerminalOrHonor(t.kind)) termOrHonor++;
      }
      for (let k = 0; k < DISTINCT_KIND_COUNT; k++) {
        const live = 4 - visible[k];
        if (counts[k] === 3) {
          score += 9.5;
          if (TileCatalog.isDragon(k) || k === TileCatalog.windToTileKind(wind)) score += 3;
        } else if (counts[k] === 2) {
          score += 4.2 + live * 0.5;
          if (TileCatalog.isDragon(k) || k === TileCatalog.windToTileKind(wind)) score += 2;
        }
      }
      score += this.scoreSuitConnectors(counts, 0, true);
      score += this.scoreSuitConnectors(counts, 9, true);

      if (bambooCount === 4 || dotsCount === 4) score += 4.5;
      else if ((bambooCount > 0 && dotsCount === 0) || (dotsCount > 0 && bambooCount === 0)) score += 2.0;
      if (honorCount === 4) score += 5.0;
      if (termOrHonor === 4) score += 2.5;
      return score;
    },

    evalSafety(controller, selfSeat, cand, visible) {
      let safety = 0, safeAll = true;
      for (let s = 0; s < 4; s++) {
        if (s === selfSeat) continue;
        const opp = controller.players[s];
        if (!opp.exposedMeld && opp.discards.length < 4) continue;
        if (controller.config.enableFuriten && opp.discards.some(d => d.kind === cand.kind)) {
          safety += 3.0;
        } else {
          safeAll = false;
          if (opp.exposedMeld) {
            const oppSuit = TileCatalog.getSuit(opp.exposedMeld.tiles[0].kind);
            if (oppSuit !== TileSuit.None && TileCatalog.getSuit(cand.kind) === oppSuit) safety -= 2.0;
            else if (oppSuit === TileSuit.None && TileCatalog.isHonor(cand.kind)) safety -= 2.2;
          }
        }
      }
      if (safeAll) safety += 1.5;
      if (visible[cand.kind] >= 3) safety += 2.5;
      else if (visible[cand.kind] === 2) safety += 0.8;
      if (controller.config.enableBonusTile && cand.kind === controller.bonusTile.kind) safety -= 1.6;
      return safety;
    },

    countVisible(controller, observerSeat) {
      const counts = new Array(DISTINCT_KIND_COUNT).fill(0);
      if (controller.config.enableBonusTile && controller.bonusTile) counts[controller.bonusTile.kind]++;
      for (const t of controller.players[observerSeat].hand) counts[t.kind]++;
      for (const p of controller.players) {
        for (const d of p.discards) counts[d.kind]++;
        if (p.exposedMeld) for (const t of p.exposedMeld.tiles) counts[t.kind]++;
      }
      return counts;
    }
  };

  class GameController {
    constructor(config, seed) {
      this.config = config || new GameConfig();
      this._rng = createRng(seed);
      this.players = [];
      this.phase = GamePhase.Idle;
      this.roundNumber = 0;
      this.dealerSeat = 0;
      this.currentSeat = 0;
      this.currentSwapDirection = SwapDirection.Left;
      this.bonusTile = null;
      this.pendingDiscard = null;
      this.lastRoundResult = null;
      this.lastDrawnTileId = -1;
      this.actionLog = [];
      this._liveWall = [];
      this._deadWall = [];
      this._listeners = [];
    }

    get liveWallCount() { return this._liveWall.length; }
    get deadWallCount() { return this._deadWall.length; }

    subscribe(fn) {
      this._listeners.push(fn);
      return () => { this._listeners = this._listeners.filter(x => x !== fn); };
    }

    _notify() {
      for (const fn of this._listeners) fn(this);
    }

    _log(cn, en) {
      this.actionLog.unshift({ cn, en, ts: Date.now() });
      if (this.actionLog.length > 40) this.actionLog.pop();
    }

    startNewMatch(names, isBotFlags) {
      const n = names || ['你 You', '右家 Bot R', '對家 Bot T', '左家 Bot L'];
      const b = isBotFlags || [false, true, true, true];
      this.players = [0, 1, 2, 3].map(i => ({
        seatIndex: i,
        name: n[i],
        isBot: b[i],
        wind: i,
        score: this.config.startingScore,
        hand: [],
        exposedMeld: null,
        discards: [],
        passLocked: false,
        pendingSwapTileId: -1,
        lastSentSwapTile: null,
        lastReceivedSwapTile: null
      }));
      this.roundNumber = 0;
      this.dealerSeat = 0;
      this.lastRoundResult = null;
      this.startNextRound();
    }

    startNextRound() {
      if (this.roundNumber > 0 && this.lastRoundResult && !this.lastRoundResult.dealerContinues) {
        this.dealerSeat = (this.dealerSeat + 1) % 4;
      }
      this.roundNumber++;
      this.lastRoundResult = null;
      this.pendingDiscard = null;
      this.lastDrawnTileId = -1;
      this.actionLog = [];

      for (let i = 0; i < 4; i++) {
        const p = this.players[i];
        p.wind = (i - this.dealerSeat + 4) % 4;
        p.hand = [];
        p.exposedMeld = null;
        p.discards = [];
        p.passLocked = false;
        p.pendingSwapTileId = -1;
        p.lastSentSwapTile = null;
        p.lastReceivedSwapTile = null;
      }

      const deck = TileCatalog.createStandardDeck();
      for (let i = deck.length - 1; i > 0; i--) {
        const j = Math.floor(this._rng() * (i + 1));
        const tmp = deck[i]; deck[i] = deck[j]; deck[j] = tmp;
      }

      let cursor = 0;
      for (let i = 0; i < 4; i++) {
        for (let c = 0; c < this.config.handSize; c++) this.players[i].hand.push(deck[cursor++]);
        TileCatalog.sortTiles(this.players[i].hand);
      }

      this._deadWall = [];
      for (let i = 0; i < this.config.deadWallSize && cursor < deck.length; i++) {
        this._deadWall.push(deck[cursor++]);
      }
      this.bonusTile = this._deadWall[0];
      this._liveWall = deck.slice(cursor);

      this.currentSeat = this.dealerSeat;
      this.currentSwapDirection = this.config.getSwapDirectionForRound(this.roundNumber);

      this._log(
        `第 ${this.roundNumber} 局開始｜莊家：${this.players[this.dealerSeat].name}｜寶牌：${TileCatalog.getChineseName(this.bonusTile.kind)}`,
        `Round ${this.roundNumber} · Dealer: ${this.players[this.dealerSeat].name} · Bonus: ${TileCatalog.getShortEnglishName(this.bonusTile.kind)}`
      );

      if (this.config.enablePreTurnSwap) {
        this.phase = GamePhase.PreTurnSwap;
      } else {
        this._beginDealerFirstDraw();
      }
      this._notify();
    }

    submitSwapTile(seatIndex, tileId) {
      if (this.phase !== GamePhase.PreTurnSwap) return false;
      const p = this.players[seatIndex];
      if (!p || !p.hand.some(t => t.id === tileId)) return false;
      p.pendingSwapTileId = tileId;

      if (this.players.every(pl => pl.pendingSwapTileId >= 0)) {
        this._executeSwap();
      } else {
        this._notify();
      }
      return true;
    }

    _executeSwap() {
      const outgoing = [];
      for (let i = 0; i < 4; i++) {
        const p = this.players[i];
        const idx = p.hand.findIndex(t => t.id === p.pendingSwapTileId);
        const tile = p.hand.splice(idx, 1)[0];
        outgoing.push(tile);
        p.lastSentSwapTile = tile;
        p.pendingSwapTileId = -1;
      }
      for (let i = 0; i < 4; i++) {
        const target = this.config.getSwapTargetSeat(i, this.currentSwapDirection);
        this.players[target].hand.push(outgoing[i]);
        this.players[target].lastReceivedSwapTile = outgoing[i];
        TileCatalog.sortTiles(this.players[target].hand);
      }
      const lbl = TileCatalog.getSwapDirectionLabel(this.currentSwapDirection);
      this._log(`完成開局換牌（${lbl.cn}）`, `1-Tile Swap complete (${lbl.en})`);
      this._beginDealerFirstDraw();
      this._notify();
    }

    _beginDealerFirstDraw() {
      this.currentSeat = this.dealerSeat;
      this._drawTileForSeat(this.dealerSeat);
      this.phase = GamePhase.PlayerTurn;
    }

    _drawTileForSeat(seatIndex) {
      if (this._liveWall.length === 0) return;
      const drawn = this._liveWall.shift();
      this.players[seatIndex].hand.push(drawn);
      this.players[seatIndex].passLocked = false;
      this.lastDrawnTileId = drawn.id;
    }

    getSelfDrawWinEvaluation(seatIndex) {
      if (this.phase !== GamePhase.PlayerTurn || seatIndex !== this.currentSeat) return makeEmptyEval();
      const p = this.players[seatIndex];
      const expected = p.exposedMeld ? 2 : 5;
      if (p.hand.length !== expected) return makeEmptyEval();
      return ScoringEngine.evaluateHand(p.hand, p.exposedMeld, p.wind, this.bonusTile.kind, true, this._liveWall.length === 0, this.config);
    }

    declareSelfDrawWin(seatIndex) {
      const ev = this.getSelfDrawWinEvaluation(seatIndex);
      if (!ev.isComplete || !ev.meetsMinimumFaan) return false;
      const p = this.players[seatIndex];
      const winTile = p.hand.find(t => t.id === this.lastDrawnTileId) || p.hand[p.hand.length - 1];
      this._finishWithWinner(seatIndex, -1, true, winTile, ev);
      return true;
    }

    discardTile(seatIndex, tileId) {
      if (this.phase !== GamePhase.PlayerTurn || seatIndex !== this.currentSeat) return false;
      const p = this.players[seatIndex];
      const idx = p.hand.findIndex(t => t.id === tileId);
      if (idx < 0) return false;

      const discarded = p.hand.splice(idx, 1)[0];
      TileCatalog.sortTiles(p.hand);
      p.discards.push(discarded);
      p.passLocked = false;
      this.lastDrawnTileId = -1;

      this._log(
        `${p.name} 打出 ${TileCatalog.getChineseName(discarded.kind)}`,
        `${p.name} discarded ${TileCatalog.getShortEnglishName(discarded.kind)}`
      );

      this._openClaimWindowOrAdvance(seatIndex, discarded);
      return true;
    }

    _openClaimWindowOrAdvance(discarderSeat, discarded) {
      const optionsBySeat = {};
      const isLastTile = this._liveWall.length === 0;

      for (let offset = 1; offset <= 3; offset++) {
        const seat = (discarderSeat + offset) % 4;
        const p = this.players[seat];
        const opts = [];

        const blockedFuriten = ScoringEngine.isFuriten(p, this.bonusTile.kind, isLastTile, this.config);
        const blockedPass = this.config.enablePassLock && p.passLocked;
        if (!blockedFuriten && !blockedPass) {
          const winEval = ScoringEngine.evaluateWithExtraTile(p.hand, p.exposedMeld, discarded, p.wind, this.bonusTile.kind, false, isLastTile, this.config);
          if (winEval.isComplete && winEval.meetsMinimumFaan) {
            opts.push({ action: ClaimActionType.Win, consumedHandTileIds: [], winPreview: winEval });
          }
        }

        if (!p.exposedMeld && !isLastTile) {
          const matching = p.hand.filter(t => t.kind === discarded.kind);
          if (matching.length >= 2) {
            opts.push({ action: ClaimActionType.Pung, consumedHandTileIds: [matching[0].id, matching[1].id] });
          }
          const suit = TileCatalog.getSuit(discarded.kind);
          if (offset === 1 && suit !== TileSuit.None) {
            const r = TileCatalog.suitRank(discarded.kind);
            const patterns = [[r - 2, r - 1], [r - 1, r + 1], [r + 1, r + 2]];
            for (const [a, b] of patterns) {
              if (a < 1 || b > 9) continue;
              const kA = TileCatalog.suitAndRankToKind(suit, a);
              const kB = TileCatalog.suitAndRankToKind(suit, b);
              const tA = p.hand.find(t => t.kind === kA);
              const tB = p.hand.find(t => t.kind === kB);
              if (tA && tB) {
                opts.push({ action: ClaimActionType.Chow, consumedHandTileIds: [tA.id, tB.id], chowKinds: [kA, kB] });
              }
            }
          }
        }

        if (opts.length > 0) {
          opts.push({ action: ClaimActionType.Pass, consumedHandTileIds: [] });
          optionsBySeat[seat] = opts;
        }
      }

      if (Object.keys(optionsBySeat).length > 0) {
        this.pendingDiscard = { discarderSeat, discardedTile: discarded, optionsBySeat, chosenBySeat: {} };
        this.phase = GamePhase.ClaimWindow;
        this._notify();
      } else {
        this._advanceOrDraw(discarderSeat);
      }
    }

    submitClaim(seatIndex, choice) {
      if (this.phase !== GamePhase.ClaimWindow || !this.pendingDiscard) return false;
      const legal = this.pendingDiscard.optionsBySeat[seatIndex];
      if (!legal) return false;

      let matched = null;
      if (!choice || choice.action === ClaimActionType.Pass) {
        matched = { action: ClaimActionType.Pass, consumedHandTileIds: [] };
      } else {
        matched = legal.find(o =>
          o.action === choice.action &&
          o.consumedHandTileIds.length === (choice.consumedHandTileIds || []).length &&
          o.consumedHandTileIds.every((id, idx) => id === choice.consumedHandTileIds[idx])
        );
      }
      if (!matched) return false;

      this.pendingDiscard.chosenBySeat[seatIndex] = matched;
      if (Object.keys(this.pendingDiscard.chosenBySeat).length >= Object.keys(this.pendingDiscard.optionsBySeat).length) {
        this._resolveClaimWindow();
      } else {
        this._notify();
      }
      return true;
    }

    _resolveClaimWindow() {
      const info = this.pendingDiscard;
      this.pendingDiscard = null;

      for (let offset = 1; offset <= 3; offset++) {
        const seat = (info.discarderSeat + offset) % 4;
        const chosen = info.chosenBySeat[seat];
        if (chosen && chosen.action === ClaimActionType.Win) {
          const disc = this.players[info.discarderSeat].discards;
          if (disc.length > 0 && disc[disc.length - 1].id === info.discardedTile.id) disc.pop();
          this.players[seat].hand.push(info.discardedTile);
          this._finishWithWinner(seat, info.discarderSeat, false, info.discardedTile, chosen.winPreview);
          return;
        }
      }

      if (this.config.enablePassLock) {
        for (const [seatStr, opts] of Object.entries(info.optionsBySeat)) {
          if (opts.some(o => o.action === ClaimActionType.Win)) {
            this.players[Number(seatStr)].passLocked = true;
          }
        }
      }

      for (let offset = 1; offset <= 3; offset++) {
        const seat = (info.discarderSeat + offset) % 4;
        const chosen = info.chosenBySeat[seat];
        if (chosen && chosen.action === ClaimActionType.Pung) {
          this._applyMeldClaim(seat, info.discarderSeat, info.discardedTile, MeldType.Pung, chosen.consumedHandTileIds);
          return;
        }
      }

      const nextSeat = (info.discarderSeat + 1) % 4;
      const chowChosen = info.chosenBySeat[nextSeat];
      if (chowChosen && chowChosen.action === ClaimActionType.Chow) {
        this._applyMeldClaim(nextSeat, info.discarderSeat, info.discardedTile, MeldType.Chow, chowChosen.consumedHandTileIds);
        return;
      }

      this._advanceOrDraw(info.discarderSeat);
    }

    _applyMeldClaim(claimerSeat, discarderSeat, discarded, type, consumedIds) {
      const disc = this.players[discarderSeat].discards;
      if (disc.length > 0 && disc[disc.length - 1].id === discarded.id) disc.pop();

      const claimer = this.players[claimerSeat];
      const meldTiles = [discarded];
      for (const id of consumedIds) {
        const idx = claimer.hand.findIndex(t => t.id === id);
        if (idx >= 0) meldTiles.push(claimer.hand.splice(idx, 1)[0]);
      }
      claimer.exposedMeld = { type, tiles: TileCatalog.sortTiles(meldTiles), isExposed: true, claimedFromSeat: discarderSeat };
      TileCatalog.sortTiles(claimer.hand);
      claimer.passLocked = false;

      this.currentSeat = claimerSeat;
      this.phase = GamePhase.PlayerTurn;
      this.lastDrawnTileId = -1;

      const cnAct = type === MeldType.Pung ? '碰' : '上';
      const enAct = type === MeldType.Pung ? 'Pung' : 'Chow';
      this._log(
        `${claimer.name} ${cnAct}了 ${TileCatalog.getChineseName(discarded.kind)}！`,
        `${claimer.name} called ${enAct} on ${TileCatalog.getShortEnglishName(discarded.kind)}!`
      );
      this._notify();
    }

    _advanceOrDraw(prevSeat) {
      if (this._liveWall.length === 0) {
        this._finishWithDraw();
        return;
      }
      this.currentSeat = (prevSeat + 1) % 4;
      this._drawTileForSeat(this.currentSeat);
      this.phase = GamePhase.PlayerTurn;
      this._notify();
    }

    _finishWithWinner(winnerSeat, discarderSeat, isSelfDraw, winTile, ev) {
      const deltas = [0, 0, 0, 0];
      if (isSelfDraw) {
        const eachPays = this.config.getSelfDrawPerOpponentPayout(ev.totalFaan);
        for (let s = 0; s < 4; s++) deltas[s] = s === winnerSeat ? eachPays * 3 : -eachPays;
      } else {
        const base = this.config.getDiscardPayout(ev.totalFaan);
        deltas[winnerSeat] = base;
        deltas[discarderSeat] = -base;
      }
      for (let s = 0; s < 4; s++) this.players[s].score += deltas[s];

      this.lastRoundResult = {
        isDraw: false,
        isSelfDraw,
        winnerSeat,
        discarderSeat,
        winningTile: winTile,
        evaluation: ev,
        scoreDeltas: deltas,
        readySeats: [false, false, false, false],
        dealerContinues: winnerSeat === this.dealerSeat
      };
      this.phase = GamePhase.RoundOver;
      this._log(
        `${this.players[winnerSeat].name} ${isSelfDraw ? '自摸' : '食糊'}！（${ev.totalFaan} 番）`,
        `${this.players[winnerSeat].name} WON (${ev.totalFaan} Faan, ${isSelfDraw ? 'Self-Draw' : 'Discard'})!`
      );
      this._notify();
    }

    _finishWithDraw() {
      const readySeats = this.players.map(p => ScoringEngine.isReady(p, this.bonusTile.kind, this.config));
      const readyCount = readySeats.filter(Boolean).length;
      const deltas = [0, 0, 0, 0];

      if (readyCount > 0 && readyCount < 4) {
        const nonReady = 4 - readyCount;
        for (let s = 0; s < 4; s++) {
          deltas[s] = readySeats[s] ? nonReady * this.config.readyBonusPerPair : -readyCount * this.config.readyBonusPerPair;
          this.players[s].score += deltas[s];
        }
      }

      this.lastRoundResult = {
        isDraw: true,
        isSelfDraw: false,
        winnerSeat: -1,
        discarderSeat: -1,
        winningTile: null,
        evaluation: null,
        scoreDeltas: deltas,
        readySeats,
        dealerContinues: true
      };
      this.phase = GamePhase.RoundOver;
      this._log(`流局（聽牌：${readyCount} 人）`, `Exhaustive Draw (Ready: ${readyCount})`);
      this._notify();
    }

    stepBots(allowHumanOverride) {
      if (this.phase === GamePhase.PreTurnSwap) {
        let acted = false;
        for (let i = 0; i < 4; i++) {
          if (this.players[i].pendingSwapTileId < 0 && (this.players[i].isBot || allowHumanOverride)) {
            const target = this.config.getSwapTargetSeat(i, this.currentSwapDirection);
            const tileId = BotAI.chooseSwapTileId(this.players[i], this.players[target].wind, this.bonusTile.kind, this.config);
            this.submitSwapTile(i, tileId);
            acted = true;
            if (this.phase !== GamePhase.PreTurnSwap) return true;
          }
        }
        return acted;
      }

      if (this.phase === GamePhase.PlayerTurn) {
        const active = this.players[this.currentSeat];
        if (!active.isBot && !allowHumanOverride) return false;
        const selfWin = this.getSelfDrawWinEvaluation(this.currentSeat);
        if (selfWin.isComplete && selfWin.meetsMinimumFaan) {
          this.declareSelfDrawWin(this.currentSeat);
          return true;
        }
        const id = BotAI.chooseDiscardTileId(this, this.currentSeat);
        this.discardTile(this.currentSeat, id);
        return true;
      }

      if (this.phase === GamePhase.ClaimWindow && this.pendingDiscard) {
        let acted = false;
        const seats = Object.keys(this.pendingDiscard.optionsBySeat).map(Number);
        for (const seat of seats) {
          if (!this.pendingDiscard) return true;
          if (this.pendingDiscard.chosenBySeat[seat]) continue;
          if (!this.players[seat].isBot && !allowHumanOverride) continue;
          const choice = BotAI.chooseClaimAction(this, seat, this.pendingDiscard.optionsBySeat[seat]);
          this.submitClaim(seat, choice);
          acted = true;
          if (this.phase !== GamePhase.ClaimWindow) return true;
        }
        return acted;
      }
      return false;
    }
  }

  const exportsObj = {
    TileSuit, TileKind, SeatWind, SwapDirection, GamePhase, MeldType, ClaimActionType,
    TileCatalog, GameConfig, ScoringEngine, BotAI, GameController
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = exportsObj;
  } else {
    global.SpeedMahjong = exportsObj;
  }
})(typeof window !== 'undefined' ? window : globalThis);
