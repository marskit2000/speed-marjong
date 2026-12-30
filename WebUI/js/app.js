(function () {
  'use strict';

  const SM = window.SpeedMahjong;
  const Tiles = window.SpeedMahjongTiles;
  const { GamePhase, ClaimActionType, MeldType, TileCatalog, ScoringEngine } = SM;

  const config = new SM.GameConfig();
  const controller = new SM.GameController(config);

  const ui = {
    peekAll: false,
    controlAll: false,
    selectedTileId: -1,
    botTimer: null,
    lastResultShownRound: -1
  };

  // DOM References
  const elHudRound = document.getElementById('hudRound');
  const elHudWall = document.getElementById('hudWall');
  const elBonusSlot = document.getElementById('bonusTileSlot');
  const elBtnPeek = document.getElementById('btnPeek');
  const elBtnControlAll = document.getElementById('btnControlAll');
  const elBtnRules = document.getElementById('btnRules');
  const elBtnLog = document.getElementById('btnLog');
  const elHubWind = document.getElementById('hubWind');
  const elHubStatus = document.getElementById('hubStatus');
  const elHubSub = document.getElementById('hubSub');
  const elTicker = document.getElementById('tickerText');
  const elActionBar = document.getElementById('actionBar');
  const elPlayerDock = document.getElementById('playerDock');

  const resultDialog = document.getElementById('resultDialog');
  const rulesDialog = document.getElementById('rulesDialog');
  const logDialog = document.getElementById('logDialog');

  function getControlledSeat() {
    if (!ui.controlAll) return 0;

    if (controller.phase === GamePhase.PreTurnSwap) {
      const pending = controller.players.find(p => p.pendingSwapTileId < 0);
      return pending ? pending.seatIndex : 0;
    }
    if (controller.phase === GamePhase.ClaimWindow && controller.pendingDiscard) {
      const seats = Object.keys(controller.pendingDiscard.optionsBySeat).map(Number);
      const pendingSeat = seats.find(s => !controller.pendingDiscard.chosenBySeat[s]);
      if (pendingSeat !== undefined) return pendingSeat;
    }
    return controller.currentSeat;
  }

  function makeTileHtml(tile, sizeClass, opts) {
    const o = opts || {};
    const isBonus = config.enableBonusTile && controller.bonusTile && tile.kind === controller.bonusTile.kind;
    const classes = ['tile-el', sizeClass];
    if (isBonus) classes.push('tile-el--bonus');
    if (o.isLatest) classes.push('tile-el--latest');
    if (o.isDrawn) classes.push('tile-el--drawn');
    const svg = Tiles.renderTileSvg(tile.kind, {
      isBonus,
      isSeatWind: o.seatWind != null && tile.kind === TileCatalog.windToTileKind(o.seatWind)
    });
    return `<span class="${classes.join(' ')}" title="${TileCatalog.getChineseName(tile.kind)} (${TileCatalog.getShortEnglishName(tile.kind)})">${svg}</span>`;
  }

  function makeTileBackHtml(sizeClass) {
    return `<span class="tile-el tile-el--back ${sizeClass}">${Tiles.renderTileBackSvg()}</span>`;
  }

  function renderTopAndSideSeats(controlledSeat) {
    [1, 2, 3].forEach(seatIdx => {
      const container = document.getElementById(`seat-${seatIdx}`);
      const p = controller.players[seatIdx];
      const isDealer = seatIdx === controller.dealerSeat;
      const isActive = (controller.phase === GamePhase.PlayerTurn && controller.currentSeat === seatIdx) ||
                       (controller.phase === GamePhase.ClaimWindow && controller.pendingDiscard && controller.pendingDiscard.optionsBySeat[seatIdx] && !controller.pendingDiscard.chosenBySeat[seatIdx]);
      const reveal = ui.peekAll || ui.controlAll || controller.phase === GamePhase.RoundOver;
      const tileClass = seatIdx === 2 ? 'tile-el--opp' : 'tile-el--opp-side';

      const meldHtml = p.exposedMeld
        ? `<div class="meld-group">${p.exposedMeld.tiles.map(t => makeTileHtml(t, tileClass, { seatWind: p.wind })).join('')}</div>`
        : '';

      const handHtml = p.hand.map(t =>
        reveal ? makeTileHtml(t, tileClass, { seatWind: p.wind }) : makeTileBackHtml(tileClass)
      ).join('');

      const badgeHtml = `
        <div class="seat-badge ${isActive ? 'is-active' : ''}">
          <span class="wind-chip ${isDealer ? 'is-dealer' : ''}">${TileCatalog.getWindChinese(p.wind)}</span>
          <span>${seatIdx === controlledSeat && ui.controlAll ? '★' : ''}${p.name}</span>
          <span class="seat-score">${p.score}</span>
        </div>`;

      if (seatIdx === 2) {
        container.innerHTML = `${badgeHtml}<div class="seat-tiles-row">${meldHtml}${handHtml}</div>`;
      } else {
        container.innerHTML = `${badgeHtml}<div class="seat-side-tiles">${meldHtml}${handHtml}</div>`;
      }
    });
  }

  function renderDiscards() {
    const latestDiscardId =
      controller.phase === GamePhase.ClaimWindow && controller.pendingDiscard
        ? controller.pendingDiscard.discardedTile.id
        : -1;

    for (let s = 0; s < 4; s++) {
      const el = document.getElementById(`discards-${s}`);
      const p = controller.players[s];
      el.innerHTML = p.discards.map((t, idx) => {
        const isLatest = t.id === latestDiscardId || (latestDiscardId === -1 && idx === p.discards.length - 1 && controller.phase === GamePhase.PlayerTurn && s === (controller.currentSeat + 3) % 4);
        return makeTileHtml(t, 'tile-el--discard', { isLatest });
      }).join('');
    }
  }

  function renderCenterHub() {
    const activePlayer = controller.players[controller.currentSeat];
    elHubWind.textContent = TileCatalog.getWindChinese(activePlayer.wind);

    if (controller.phase === GamePhase.PreTurnSwap) {
      const lbl = TileCatalog.getSwapDirectionLabel(controller.currentSwapDirection);
      elHubStatus.textContent = '開局換牌';
      elHubSub.textContent = `${lbl.cn} · ${lbl.en}`;
    } else if (controller.phase === GamePhase.ClaimWindow) {
      elHubStatus.textContent = '搶牌窗口';
      elHubSub.textContent = 'Claim Window';
    } else if (controller.phase === GamePhase.RoundOver) {
      elHubStatus.textContent = controller.lastRoundResult && controller.lastRoundResult.isDraw ? '流局 Draw' : '食糊 Win';
      elHubSub.textContent = `R${controller.roundNumber} End`;
    } else {
      elHubStatus.textContent = `${activePlayer.name}`;
      elHubSub.textContent = `${TileCatalog.getWindEnglish(activePlayer.wind)} Turn`;
    }
  }

  function renderActionBar(controlledSeat) {
    const p = controller.players[controlledSeat];
    elActionBar.innerHTML = '';

    if (controller.phase === GamePhase.PreTurnSwap) {
      if (p.pendingSwapTileId >= 0) {
        elActionBar.innerHTML = `<div class="action-hint">已揀牌，等待其他玩家… <strong>Waiting for swap…</strong></div>`;
        return;
      }
      const lbl = TileCatalog.getSwapDirectionLabel(controller.currentSwapDirection);
      const hint = document.createElement('div');
      hint.className = 'action-hint';
      hint.innerHTML = `<strong>開局換牌</strong>（${lbl.cn} / ${lbl.en}）：揀 1 張牌`;
      elActionBar.appendChild(hint);

      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'btn btn-primary';
      btn.textContent = '確認換牌 Swap';
      btn.disabled = ui.selectedTileId < 0 || !p.hand.some(t => t.id === ui.selectedTileId);
      btn.addEventListener('click', () => handleConfirmSwap(controlledSeat));
      elActionBar.appendChild(btn);
      return;
    }

    if (controller.phase === GamePhase.ClaimWindow && controller.pendingDiscard) {
      const opts = controller.pendingDiscard.optionsBySeat[controlledSeat];
      const alreadyChosen = !!controller.pendingDiscard.chosenBySeat[controlledSeat];
      if (!opts || alreadyChosen) {
        elActionBar.innerHTML = `<div class="action-hint">等待對手決定… <strong>Waiting for claims…</strong></div>`;
        return;
      }

      const disc = controller.pendingDiscard.discardedTile;
      const lead = document.createElement('div');
      lead.className = 'action-hint';
      lead.innerHTML = `可搶 <strong>${TileCatalog.getChineseName(disc.kind)} (${TileCatalog.getShortEnglishName(disc.kind)})</strong>：`;
      elActionBar.appendChild(lead);

      opts.forEach(opt => {
        const btn = document.createElement('button');
        btn.type = 'button';
        if (opt.action === ClaimActionType.Win) {
          btn.className = 'btn btn-win';
          btn.textContent = `食糊 WIN (+${opt.winPreview.totalFaan}番)`;
        } else if (opt.action === ClaimActionType.Pung) {
          btn.className = 'btn btn-pung';
          btn.textContent = '碰 Pung';
        } else if (opt.action === ClaimActionType.Chow) {
          btn.className = 'btn btn-chow';
          const suitLabel = TileCatalog.getSuitChinese(TileCatalog.getSuit(disc.kind));
          const pairText = opt.chowKinds ? opt.chowKinds.map(k => TileCatalog.suitRank(k)).join('-') + suitLabel : '';
          btn.textContent = `上 Chow (${pairText})`;
        } else {
          btn.className = 'btn btn-pass';
          btn.textContent = '過 Pass';
        }
        btn.addEventListener('click', () => {
          ui.selectedTileId = -1;
          controller.submitClaim(controlledSeat, opt);
          scheduleBotTurn();
        });
        elActionBar.appendChild(btn);
      });
      return;
    }

    if (controller.phase === GamePhase.PlayerTurn) {
      if (controller.currentSeat !== controlledSeat) {
        elActionBar.innerHTML = `<div class="action-hint">輪到 <strong>${controller.players[controller.currentSeat].name}</strong> 思考中…</div>`;
        return;
      }

      const selfWin = controller.getSelfDrawWinEvaluation(controlledSeat);
      if (selfWin.isComplete && selfWin.meetsMinimumFaan) {
        const winBtn = document.createElement('button');
        winBtn.type = 'button';
        winBtn.className = 'btn btn-win';
        winBtn.textContent = `自摸 SELF-DRAW (+${selfWin.totalFaan}番)`;
        winBtn.addEventListener('click', () => {
          ui.selectedTileId = -1;
          controller.declareSelfDrawWin(controlledSeat);
        });
        elActionBar.appendChild(winBtn);
      }

      // Live discard preview (Tenpai waits & Furiten warning)
      const selectedTile = p.hand.find(t => t.id === ui.selectedTileId);
      if (selectedTile) {
        const rem = p.hand.filter(t => t.id !== selectedTile.id);
        const sim = {
          seatIndex: p.seatIndex,
          wind: p.wind,
          hand: rem,
          exposedMeld: p.exposedMeld,
          discards: p.discards.concat([selectedTile])
        };
        const discardWaits = ScoringEngine.getWinningWaits(sim, controller.bonusTile.kind, false, false, config);
        const selfWaits = ScoringEngine.getWinningWaits(sim, controller.bonusTile.kind, true, false, config);
        const furiten = ScoringEngine.isFuriten(sim, controller.bonusTile.kind, false, config);

        const preview = document.createElement('div');
        preview.className = 'action-hint' + (furiten ? ' action-hint--warn' : '');
        if (discardWaits.length > 0) {
          const names = discardWaits.map(k => TileCatalog.getChineseName(k)).join('、');
          preview.innerHTML = furiten
            ? `⚠ 打出後<strong>振聽</strong>（僅可自摸：${names}）`
            : `聽牌 Ready：<strong>${names}</strong>`;
        } else if (selfWaits.length > 0) {
          const names = selfWaits.map(k => TileCatalog.getChineseName(k)).join('、');
          preview.innerHTML = `僅限<strong>自摸</strong>（1實番）：${names}`;
        } else {
          preview.innerHTML = `再按一下或點「打出」棄掉 <strong>${TileCatalog.getChineseName(selectedTile.kind)}</strong>`;
        }
        elActionBar.appendChild(preview);

        const discBtn = document.createElement('button');
        discBtn.type = 'button';
        discBtn.className = 'btn btn-primary';
        discBtn.textContent = '打出 Discard';
        discBtn.addEventListener('click', () => handleConfirmDiscard(controlledSeat));
        elActionBar.appendChild(discBtn);
      } else {
        const hint = document.createElement('div');
        hint.className = 'action-hint';
        hint.innerHTML = `輪到你出牌 · Tap a tile to preview & discard`;
        elActionBar.appendChild(hint);
      }
      return;
    }

    if (controller.phase === GamePhase.RoundOver) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'btn btn-primary';
      btn.textContent = '查看結算 / 下一局 View Result';
      btn.addEventListener('click', () => openResultDialog());
      elActionBar.appendChild(btn);
    }
  }

  function renderPlayerDock(controlledSeat) {
    const p = controller.players[controlledSeat];
    const isDealer = controlledSeat === controller.dealerSeat;
    const canInteractSwap = controller.phase === GamePhase.PreTurnSwap && p.pendingSwapTileId < 0;
    const canInteractDiscard = controller.phase === GamePhase.PlayerTurn && controller.currentSeat === controlledSeat;
    const isInteractive = canInteractSwap || canInteractDiscard;

    const isReadyNow = ScoringEngine.isReady(p, controller.bonusTile.kind, config);
    const isFuritenNow = ScoringEngine.isFuriten(p, controller.bonusTile.kind, false, config);

    const statusTags = [];
    if (ui.controlAll) statusTags.push(`<span class="status-tag status-tag--control">操控 Seat ${controlledSeat}</span>`);
    if (isReadyNow) statusTags.push(`<span class="status-tag status-tag--ready">叫糊 Ready</span>`);
    if (isFuritenNow) statusTags.push(`<span class="status-tag status-tag--furiten">振聽 Furiten</span>`);
    if (p.passLocked) statusTags.push(`<span class="status-tag status-tag--furiten">過水 Pass-Lock</span>`);

    const meldHtml = p.exposedMeld
      ? `<div class="meld-group">${p.exposedMeld.tiles.map(t => makeTileHtml(t, 'tile-el--meld', { seatWind: p.wind })).join('')}</div>`
      : '';

    // Keep newly drawn tile cleanly separated on the right when it's this seat's turn
    let orderedHand = p.hand.slice();
    let drawnTileId = -1;
    if (canInteractDiscard && controller.lastDrawnTileId >= 0) {
      const dIdx = orderedHand.findIndex(t => t.id === controller.lastDrawnTileId);
      if (dIdx >= 0) {
        const [drawnTile] = orderedHand.splice(dIdx, 1);
        TileCatalog.sortTiles(orderedHand);
        orderedHand.push(drawnTile);
        drawnTileId = drawnTile.id;
      }
    }

    elPlayerDock.innerHTML = `
      <div class="dock-header">
        <div class="seat-badge ${isInteractive ? 'is-active' : ''}">
          <span class="wind-chip ${isDealer ? 'is-dealer' : ''}">${TileCatalog.getWindChinese(p.wind)}</span>
          <span>${p.name} (${TileCatalog.getWindEnglish(p.wind)})</span>
          <span class="seat-score">${p.score} pts</span>
        </div>
        <div class="dock-pills">${statusTags.join('')}</div>
      </div>
      <div class="dock-hand-area">
        ${meldHtml}
        <div class="hand-row" id="dockHandRow"></div>
      </div>`;

    const handRow = document.getElementById('dockHandRow');
    orderedHand.forEach(tile => {
      const isBonus = config.enableBonusTile && controller.bonusTile && tile.kind === controller.bonusTile.kind;
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'tile-el tile-el--hand tile-btn';
      if (isBonus) btn.classList.add('tile-el--bonus');
      if (tile.id === drawnTileId) btn.classList.add('tile-el--drawn');
      if (tile.id === ui.selectedTileId) btn.classList.add('is-selected');
      btn.disabled = !isInteractive;
      btn.setAttribute('aria-label', `${TileCatalog.getChineseName(tile.kind)} ${TileCatalog.getShortEnglishName(tile.kind)}`);
      btn.innerHTML = Tiles.renderTileSvg(tile.kind, {
        isBonus,
        isSeatWind: tile.kind === TileCatalog.windToTileKind(p.wind)
      });

      btn.addEventListener('click', () => {
        if (!isInteractive) return;
        if (ui.selectedTileId === tile.id) {
          // Second tap confirms action immediately for fast mobile play
          if (canInteractSwap) handleConfirmSwap(controlledSeat);
          else if (canInteractDiscard) handleConfirmDiscard(controlledSeat);
        } else {
          ui.selectedTileId = tile.id;
          renderAll();
        }
      });

      handRow.appendChild(btn);
    });
  }

  function handleConfirmSwap(seatIndex) {
    if (ui.selectedTileId < 0) return;
    const chosenId = ui.selectedTileId;
    ui.selectedTileId = -1;
    controller.submitSwapTile(seatIndex, chosenId);
    scheduleBotTurn();
  }

  function handleConfirmDiscard(seatIndex) {
    if (ui.selectedTileId < 0) return;
    const chosenId = ui.selectedTileId;
    ui.selectedTileId = -1;
    controller.discardTile(seatIndex, chosenId);
    scheduleBotTurn();
  }

  function openResultDialog() {
    const res = controller.lastRoundResult;
    if (!res) return;

    const elTitle = document.getElementById('resultTitle');
    const elSub = document.getElementById('resultSubtitle');
    const elBadge = document.getElementById('resultFaanBadge');
    const elHandArea = document.getElementById('resultHandArea');
    const elBreakdown = document.getElementById('resultBreakdown');
    const elBoard = document.getElementById('resultScoreboard');

    if (res.isDraw) {
      elTitle.textContent = '流局 · Exhaustive Draw';
      elSub.textContent = '牌山已盡 · Ready Bonus Settled (莊家連莊)';
      elBadge.textContent = '流局';
      elHandArea.innerHTML = controller.players.map((p, s) =>
        `<div style="font-size:11px;text-align:center;"><strong>${p.name}</strong><br>${res.readySeats[s] ? '✅ 叫糊 Ready' : '— 未聽'}</div>`
      ).join('');
      elBreakdown.innerHTML = `<li><span>聽牌費 Ready Bonus</span><strong>±${config.readyBonusPerPair} pt / pair</strong></li>`;
    } else {
      const winner = controller.players[res.winnerSeat];
      const ev = res.evaluation;
      elTitle.textContent = res.isSelfDraw ? `自摸！Self-Draw` : `食糊！Discard Win`;
      const fromText = res.isSelfDraw
        ? `${winner.name} 自摸贏三家`
        : `${winner.name} 食 ${controller.players[res.discarderSeat].name} 出銃`;
      elSub.textContent = `${fromText}${res.dealerContinues ? ' · 連莊' : ''}`;
      elBadge.textContent = `${ev.totalFaan} 番 Faan`;

      const meldHtml = `<div class="meld-group">${ev.winningMeld.tiles.map(t => makeTileHtml(t, 'tile-el--meld', { seatWind: winner.wind })).join('')}</div>`;
      const pairHtml = `<div class="hand-row" style="gap:3px;">${ev.winningPair.map(t => makeTileHtml(t, 'tile-el--meld', { seatWind: winner.wind })).join('')}</div>`;
      elHandArea.innerHTML = `${meldHtml}${pairHtml}`;

      elBreakdown.innerHTML = ev.breakdown.map(item =>
        `<li class="${item.isBonus ? 'is-bonus' : ''}"><span>${item.cn} · ${item.en}</span><strong>+${item.faan} 番</strong></li>`
      ).join('');
    }

    elBoard.innerHTML = controller.players.map((p, s) => {
      const d = res.scoreDeltas[s];
      const dStr = d > 0 ? `+${d}` : `${d}`;
      const cls = d > 0 ? 'score-delta-pos' : (d < 0 ? 'score-delta-neg' : '');
      return `<div class="score-row"><span>${TileCatalog.getWindChinese(p.wind)} ${p.name}</span><span><strong>${p.score}</strong> <span class="${cls}">(${dStr})</span></span></div>`;
    }).join('');

    if (!resultDialog.open) resultDialog.showModal();
  }

  function renderLogModal() {
    const list = document.getElementById('logList');
    list.innerHTML = controller.actionLog.map(entry =>
      `<li>${entry.cn} <span style="opacity:.65">(${entry.en})</span></li>`
    ).join('');
  }

  function renderAll() {
    const controlledSeat = getControlledSeat();

    elHudRound.textContent = `R${controller.roundNumber} · 第${controller.roundNumber}局`;
    elHudWall.textContent = `牌山 ${controller.liveWallCount}`;
    if (controller.bonusTile) {
      elBonusSlot.innerHTML = makeTileHtml(controller.bonusTile, 'tile-el--mini');
    }

    renderTopAndSideSeats(controlledSeat);
    renderDiscards();
    renderCenterHub();
    renderActionBar(controlledSeat);
    renderPlayerDock(controlledSeat);

    // Update ticker with latest action or swap memory
    const p0 = controller.players[controlledSeat];
    if (controller.actionLog.length > 0) {
      const top = controller.actionLog[0];
      const swapMemo = p0.lastSentSwapTile && p0.lastReceivedSwapTile
        ? ` [換:${TileCatalog.getChineseName(p0.lastSentSwapTile.kind)}→${TileCatalog.getChineseName(p0.lastReceivedSwapTile.kind)}]`
        : '';
      elTicker.textContent = `${top.cn}${swapMemo}`;
    }

    if (logDialog.open) renderLogModal();

    if (controller.phase === GamePhase.RoundOver && ui.lastResultShownRound !== controller.roundNumber) {
      ui.lastResultShownRound = controller.roundNumber;
      setTimeout(() => openResultDialog(), 280);
    }
  }

  function clearBotTimer() {
    if (ui.botTimer) {
      clearTimeout(ui.botTimer);
      ui.botTimer = null;
    }
  }

  function scheduleBotTurn() {
    clearBotTimer();
    if (ui.controlAll) return;
    if (controller.phase === GamePhase.RoundOver || controller.phase === GamePhase.Idle) return;

    // Check if any bot can act now
    let botNeedsToAct = false;
    if (controller.phase === GamePhase.PreTurnSwap) {
      botNeedsToAct = controller.players.some(p => p.isBot && p.pendingSwapTileId < 0);
    } else if (controller.phase === GamePhase.PlayerTurn) {
      botNeedsToAct = controller.players[controller.currentSeat].isBot;
    } else if (controller.phase === GamePhase.ClaimWindow && controller.pendingDiscard) {
      const seats = Object.keys(controller.pendingDiscard.optionsBySeat).map(Number);
      botNeedsToAct = seats.some(s => controller.players[s].isBot && !controller.pendingDiscard.chosenBySeat[s]);
    }

    if (!botNeedsToAct) return;

    ui.botTimer = setTimeout(() => {
      ui.botTimer = null;
      if (controller.stepBots(false)) {
        scheduleBotTurn();
      }
    }, 520);
  }

  // Wire Controls & Dialogs
  elBtnPeek.addEventListener('click', () => {
    ui.peekAll = !ui.peekAll;
    elBtnPeek.setAttribute('aria-pressed', String(ui.peekAll));
    renderAll();
  });

  elBtnControlAll.addEventListener('click', () => {
    ui.controlAll = !ui.controlAll;
    elBtnControlAll.setAttribute('aria-pressed', String(ui.controlAll));
    ui.selectedTileId = -1;
    clearBotTimer();
    renderAll();
    if (!ui.controlAll) scheduleBotTurn();
  });

  elBtnRules.addEventListener('click', () => rulesDialog.showModal());
  document.getElementById('btnCloseRules').addEventListener('click', () => rulesDialog.close());
  document.getElementById('btnDoneRules').addEventListener('click', () => rulesDialog.close());
  document.getElementById('btnResetMatchInRules').addEventListener('click', () => {
    rulesDialog.close();
    startFreshMatch();
  });

  elBtnLog.addEventListener('click', () => {
    renderLogModal();
    logDialog.showModal();
  });
  document.getElementById('btnCloseLog').addEventListener('click', () => logDialog.close());
  document.getElementById('btnStepBot').addEventListener('click', () => {
    controller.stepBots(true);
    renderLogModal();
  });
  document.getElementById('btnResetFromLog').addEventListener('click', () => {
    logDialog.close();
    startFreshMatch();
  });

  document.getElementById('btnNextRound').addEventListener('click', () => {
    resultDialog.close();
    ui.selectedTileId = -1;
    controller.startNextRound();
    scheduleBotTurn();
  });

  document.getElementById('btnNewMatchFromResult').addEventListener('click', () => {
    resultDialog.close();
    startFreshMatch();
  });

  // Backdrop click light-dismiss fallback for rules & log dialogs
  [rulesDialog, logDialog].forEach(dlg => {
    dlg.addEventListener('click', e => {
      if (e.target === dlg) dlg.close();
    });
  });

  function startFreshMatch() {
    clearBotTimer();
    ui.selectedTileId = -1;
    ui.lastResultShownRound = -1;
    controller.startNewMatch();
    scheduleBotTurn();
  }

  controller.subscribe(() => renderAll());
  startFreshMatch();
})();
