/**
 * Crisp Vector SVG Renderer for all 25 Mahjong Tile Types:
 * - 0..8:   1-9 Bamboo (索子)
 * - 9..17:  1-9 Dots   (筒子)
 * - 18..21: 4 Winds    (東/南/西/北)
 * - 22..24: 3 Dragons  (中/發/白)
 * Plus jade tile back and golden Bonus Tile (寶) badge.
 */
(function (global) {
  'use strict';

  const GREEN = '#167a44';
  const RED = '#c82828';
  const BLUE = '#1d4d8f';
  const INK = '#1c2430';

  function stalk(x, y, h, color) {
    const r = 3.2;
    return `
      <g>
        <rect x="${x - r}" y="${y}" width="${r * 2}" height="${h}" rx="${r}" fill="${color}" />
        <line x1="${x - r - 0.6}" y1="${y + h * 0.5}" x2="${x + r + 0.6}" y2="${y + h * 0.5}" stroke="#fffcf5" stroke-width="1.3" />
        <circle cx="${x}" cy="${y + 2.2}" r="1.1" fill="#fffcf5" opacity="0.65" />
        <circle cx="${x}" cy="${y + h - 2.2}" r="1.1" fill="#fffcf5" opacity="0.65" />
      </g>`;
  }

  function dot(x, y, r, color) {
    return `
      <g>
        <circle cx="${x}" cy="${y}" r="${r}" fill="${color}" />
        <circle cx="${x}" cy="${y}" r="${(r * 0.62).toFixed(1)}" fill="none" stroke="#fffcf5" stroke-width="1.4" />
        <circle cx="${x}" cy="${y}" r="${(r * 0.24).toFixed(1)}" fill="#fffcf5" />
      </g>`;
  }

  function bambooArt(rank) {
    switch (rank) {
      case 1:
        return `
          <g transform="translate(30,44)">
            <ellipse cx="0" cy="4" rx="13" ry="15" fill="${GREEN}" opacity="0.14"/>
            <path d="M-11,12 C-12,0 -5,-8 0,-15 C5,-8 12,0 11,12 C5,9 -5,9 -11,12 Z" fill="${GREEN}"/>
            <path d="M-6,9 C-5,0 -2,-5 0,-10 C2,-5 5,0 6,9 Z" fill="${RED}"/>
            <circle cx="0" cy="-16" r="5" fill="${BLUE}"/>
            <circle cx="2" cy="-17" r="1.2" fill="#fff"/>
            <polygon points="5,-16 11,-14 5,-12" fill="#d97706"/>
            <path d="M-8,15 L-2,11 L0,16 L2,11 L8,15" fill="none" stroke="${BLUE}" stroke-width="2" stroke-linecap="round"/>
          </g>`;
      case 2:
        return stalk(30, 16, 23, BLUE) + stalk(30, 44, 23, GREEN);
      case 3:
        return stalk(30, 16, 22, BLUE) + stalk(20, 44, 22, GREEN) + stalk(40, 44, 22, GREEN);
      case 4:
        return stalk(20, 16, 22, BLUE) + stalk(40, 16, 22, GREEN) + stalk(20, 44, 22, GREEN) + stalk(40, 44, 22, BLUE);
      case 5:
        return stalk(17, 16, 22, GREEN) + stalk(43, 16, 22, BLUE) + stalk(30, 30, 22, RED) + stalk(17, 44, 22, BLUE) + stalk(43, 44, 22, GREEN);
      case 6:
        return stalk(17, 16, 22, GREEN) + stalk(30, 16, 22, GREEN) + stalk(43, 16, 22, GREEN) +
               stalk(17, 44, 22, BLUE) + stalk(30, 44, 22, BLUE) + stalk(43, 44, 22, BLUE);
      case 7:
        return stalk(30, 11, 17, RED) +
               stalk(17, 32, 16, GREEN) + stalk(30, 32, 16, BLUE) + stalk(43, 32, 16, GREEN) +
               stalk(17, 52, 16, GREEN) + stalk(30, 52, 16, BLUE) + stalk(43, 52, 16, GREEN);
      case 8:
        return stalk(16, 15, 22, GREEN) + stalk(30, 15, 22, BLUE) + stalk(44, 15, 22, GREEN) +
               `<path d="M19,40 L30,31 L41,40" fill="none" stroke="${GREEN}" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"/>` +
               `<path d="M19,43 L30,52 L41,43" fill="none" stroke="${BLUE}" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"/>` +
               stalk(16, 48, 20, BLUE) + stalk(44, 48, 20, BLUE);
      case 9:
        return stalk(17, 12, 16, RED) + stalk(30, 12, 16, BLUE) + stalk(43, 12, 16, GREEN) +
               stalk(17, 32, 16, RED) + stalk(30, 32, 16, BLUE) + stalk(43, 32, 16, GREEN) +
               stalk(17, 52, 16, RED) + stalk(30, 52, 16, BLUE) + stalk(43, 52, 16, GREEN);
      default:
        return '';
    }
  }

  function dotsArt(rank) {
    switch (rank) {
      case 1:
        // Classic Ornate 1-Dot Medallion (大餅)
        return `
          <g transform="translate(30,43)">
            <circle r="18" fill="${BLUE}" />
            <circle r="14.5" fill="none" stroke="#fffcf5" stroke-width="1.5" stroke-dasharray="3.2 2.4" />
            <circle r="10.5" fill="${GREEN}" />
            <circle r="6" fill="${RED}" stroke="#fffcf5" stroke-width="1.4" />
            <circle r="2" fill="#fffcf5" />
          </g>`;
      case 2:
        return dot(30, 27, 10.5, GREEN) + dot(30, 56, 10.5, BLUE);
      case 3:
        return dot(18, 23, 8.8, BLUE) + dot(30, 42, 8.8, RED) + dot(42, 61, 8.8, GREEN);
      case 4:
        return dot(20, 27, 9, BLUE) + dot(40, 27, 9, GREEN) +
               dot(20, 56, 9, GREEN) + dot(40, 56, 9, BLUE);
      case 5:
        return dot(18, 23, 8, BLUE) + dot(42, 23, 8, GREEN) +
               dot(30, 42, 8.5, RED) +
               dot(18, 61, 8, GREEN) + dot(42, 61, 8, BLUE);
      case 6:
        return dot(20, 22, 7.6, GREEN) + dot(40, 22, 7.6, GREEN) +
               dot(20, 44, 7.6, RED) + dot(40, 44, 7.6, RED) +
               dot(20, 62, 7.6, RED) + dot(40, 62, 7.6, RED);
      case 7:
        return dot(16, 19, 6.6, GREEN) + dot(30, 24, 6.6, GREEN) + dot(44, 29, 6.6, GREEN) +
               dot(20, 46, 7.4, RED) + dot(40, 46, 7.4, RED) +
               dot(20, 63, 7.4, RED) + dot(40, 63, 7.4, RED);
      case 8:
        return dot(20, 17, 6.8, BLUE) + dot(40, 17, 6.8, BLUE) +
               dot(20, 33, 6.8, BLUE) + dot(40, 33, 6.8, BLUE) +
               dot(20, 49, 6.8, BLUE) + dot(40, 49, 6.8, BLUE) +
               dot(20, 65, 6.8, BLUE) + dot(40, 65, 6.8, BLUE);
      case 9:
        return dot(16, 21, 6.6, RED) + dot(30, 21, 6.6, RED) + dot(44, 21, 6.6, RED) +
               dot(16, 42, 6.6, BLUE) + dot(30, 42, 6.6, BLUE) + dot(44, 42, 6.6, BLUE) +
               dot(16, 63, 6.6, GREEN) + dot(30, 63, 6.6, GREEN) + dot(44, 63, 6.6, GREEN);
      default:
        return '';
    }
  }

  function renderTileSvg(kind, options) {
    const opts = options || {};
    const isBonus = !!opts.isBonus;
    const isSeatWind = !!opts.isSeatWind;
    const showIndex = opts.showIndex !== false;

    let body = '';
    let cornerTag = '';

    if (kind >= 0 && kind <= 8) {
      const rank = kind + 1;
      body = bambooArt(rank);
      cornerTag = showIndex ? `<text x="4" y="10" font-size="8.5" font-weight="800" fill="${GREEN}" font-family="system-ui,sans-serif">${rank}B</text>` : '';
    } else if (kind >= 9 && kind <= 17) {
      const rank = kind - 9 + 1;
      body = dotsArt(rank);
      cornerTag = showIndex ? `<text x="4" y="10" font-size="8.5" font-weight="800" fill="${BLUE}" font-family="system-ui,sans-serif">${rank}D</text>` : '';
    } else if (kind >= 18 && kind <= 21) {
      const chars = ['東', '南', '西', '北'];
      const en = ['E', 'S', 'W', 'N'];
      const idx = kind - 18;
      const color = isSeatWind ? RED : INK;
      body = `<text x="30" y="54" text-anchor="middle" font-size="36" font-weight="900" fill="${color}" font-family="'Noto Serif TC','PMingLiU','Songti TC',serif">${chars[idx]}</text>`;
      cornerTag = showIndex ? `<text x="7" y="13" font-size="9.5" font-weight="800" fill="${color}" font-family="system-ui,sans-serif">${en[idx]}</text>` : '';
    } else if (kind === 22) {
      body = `<text x="30" y="55" text-anchor="middle" font-size="37" font-weight="900" fill="${RED}" font-family="'Noto Serif TC','PMingLiU','Songti TC',serif">中</text>`;
      cornerTag = showIndex ? `<text x="7" y="13" font-size="9" font-weight="800" fill="${RED}" font-family="system-ui,sans-serif">R</text>` : '';
    } else if (kind === 23) {
      body = `<text x="30" y="55" text-anchor="middle" font-size="36" font-weight="900" fill="${GREEN}" font-family="'Noto Serif TC','PMingLiU','Songti TC',serif">發</text>`;
      cornerTag = showIndex ? `<text x="7" y="13" font-size="9" font-weight="800" fill="${GREEN}" font-family="system-ui,sans-serif">G</text>` : '';
    } else if (kind === 24) {
      body = `
        <rect x="13" y="16" width="34" height="48" rx="4" fill="none" stroke="${BLUE}" stroke-width="3.2"/>
        <rect x="17.5" y="20.5" width="25" height="39" rx="2" fill="none" stroke="${BLUE}" stroke-width="1.3" stroke-dasharray="3 2"/>`;
      cornerTag = showIndex ? `<text x="7" y="13" font-size="9" font-weight="800" fill="${BLUE}" font-family="system-ui,sans-serif">W</text>` : '';
    }

    const bonusPip = isBonus
      ? `<g transform="translate(49,11)"><circle r="6.5" fill="#f59e0b"/><text y="3.2" text-anchor="middle" font-size="8.5" font-weight="900" fill="#fff" font-family="sans-serif">寶</text></g>`
      : '';

    return `<svg viewBox="0 0 60 80" class="tile-svg" aria-hidden="true">${cornerTag}${body}${bonusPip}</svg>`;
  }

  function renderTileBackSvg() {
    return `<svg viewBox="0 0 60 80" class="tile-svg tile-svg--back" aria-hidden="true">
      <rect x="6" y="7" width="48" height="66" rx="6" fill="none" stroke="rgba(255,255,255,0.28)" stroke-width="2"/>
      <path d="M30,22 L42,40 L30,58 L18,40 Z" fill="rgba(255,255,255,0.16)" stroke="rgba(255,255,255,0.35)" stroke-width="1.5"/>
    </svg>`;
  }

  global.SpeedMahjongTiles = { renderTileSvg, renderTileBackSvg };
})(window);
