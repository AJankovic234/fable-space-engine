import { regeln, wiederholbar } from "../Game/Progression/experience.js";
import { trees, talents } from "../Game/Progression/talents.js";
import { gates, byId, preview, progress, level, invested, award, blockers, canAdd, changePlan, finishPlan } from "./talent-preview.js";

const fmt = n => Math.round(n).toLocaleString("de-DE");
const icons = [
  '<path d="m3 10 13-7 13 7v13l-13 7-13-7zM3 10l13 7 13-7M16 17v13M10 6l13 7v7"/>',
  '<path d="M16 2 29 28 16 21 3 28zM16 2v19M10 29l6-3 6 3"/>',
  '<path d="m16 2 6 14-6-3-6 3zM6 13l5 13-5-3-5 3zm20 0 5 13-5-3-5 3zM16 18v12m-4-10 4 3 4-3"/>',
];
const glyph = id => `<svg class="talent-symbol" viewBox="0 0 32 32" aria-hidden="true"><use href="/assets/icons/talents.svg#${id}"/></svg>`;
const lock = '<svg class="talent-lock" viewBox="0 0 16 16" aria-hidden="true"><path d="M4 7V5a4 4 0 1 1 8 0v2h2v8H2V7zm2 0h4V5a2 2 0 0 0-4 0z"/></svg>';
const position = n => n.master ? 2 + n.col*2 : 1 + n.col*2;

// All five rows share their coordinates with the SVG. Branches bend in the
// space between rows, so no font measurements or resize handlers are needed.
function branch(tree, i) {
  const members = talents.filter(n => n.tree === i);
  const links = members.flatMap(n => n.prev.map(id => {
    const x = position(byId[id]) * 100, end = position(n) * 100, y = (n.tier-1)*100;
    return `<path data-from="${id}" data-to="${n.id}" d="M${x} ${y-15} V${y} H${end} V${y+15} M${end-5} ${y+10}l5 5 5-5"/>`;
  }));
  return `<section class="talent-tree" style="--accent:${tree.color}" data-tree="${i}" aria-label="${tree.name}">
    <header>
      <svg viewBox="0 0 32 32" aria-hidden="true">${icons[i]}</svg>
      <div><h3>${tree.name}</h3><span class="talent-trial" title="${tree.goal}"></span></div>
      <b class="tree-count"></b>
    </header>
    <div class="talent-grid">
      <svg class="talent-links" viewBox="0 0 600 500" preserveAspectRatio="none" aria-hidden="true">${links.join("")}</svg>
      ${members.map(n => `<button type="button" class="talent-node${n.master ? " master" : ""}" data-talent="${n.id}"
         style="grid-column:${position(n)} / span 2; grid-row:${n.tier}">
        <span class="talent-medallion">${glyph(n.id)}<span class="talent-state"></span><b></b></span>
        <span class="talent-name">${n.name}</span>
      </button>`).join("")}
    </div>
  </section>`;
}

function panel(sectors, cap) {
  return `<header class="talent-top">
    <div class="talent-title"><strong>Talentbaum <small>Vorschau</small></strong><span>Beispielpilot · Kein Einfluss auf deinen Flug</span></div>
    <div class="talent-rank">
      <div class="rank-insignia">
        <svg viewBox="0 0 94 58" aria-hidden="true"><path d="m47 2 24 13v28L47 56 23 43V15zM24 19H2l5 6h16M23 30H9l6 6h8m47-17h22l-5 6H71m0 5h14l-6 6h-8"/><path d="M37 43l10 5 10-5M37 15l10-5 10 5"/></svg>
        <b id="talent-rank"></b>
      </div>
      <div class="talent-xp"><div><strong>Pilotenrang</strong><span id="talent-xp-label"></span></div>
        <div class="xp-track" role="progressbar" aria-label="Erfahrungspunkte"><i></i></div>
      </div>
    </div>
    <div class="talent-budget"><b id="tp-free"></b><div><strong>TP frei</strong><small id="tp-used"></small></div></div>
    <button type="button" id="trial-open" aria-controls="trial-panel" aria-expanded="false">EP testen <span>＋</span></button>
  </header>
  <div id="trial-panel" hidden>
    <header><h3>EP simulieren</h3><button type="button" id="trial-close" aria-label="Simulation schließen">×</button></header>
    <p>Jeder Rang, jedes Relikt und jede Meisterprobe bringt einen Talentpunkt. Beim Schließen des Bordcomputers endet die Vorschau.</p>
    <label>Beispielpilot<select id="trial-profile">
      <option value="example">Rang 14 · 3 Relikte</option>
      <option value="start">Rang 1 · Neubeginn</option>
      <option value="veteran">Rang ${cap} · alle Meisterproben</option>
    </select></label>
    <label>Sektor<select id="trial-sector">${sectors.map((sector,i) =>
      `<option value="${i}">${sector.Name} · Rang ${regeln.band(sector.DangerLevel).join("–")}</option>`).join("")}</select></label>
    <label>Tätigkeit<select id="trial-activity">${Object.entries(wiederholbar).map(([id,a]) =>
      `<option value="${id}">${a.was.split(" (")[0]}</option>`).join("")}</select></label>
    <p id="trial-result" role="status"></p>
    <button id="trial-award" type="button"></button>
    <button id="trial-reset" type="button">Beispiel zurücksetzen</button>
  </div>
  <nav class="talent-tabs" aria-label="Talentbäume">${trees.map((tree,i) =>
    `<button type="button" style="--accent:${tree.color}" data-branch="${i}">${tree.name}</button>`).join("")}</nav>
  <div class="talent-board">
    <div class="talent-tiers" aria-label="Ebenen">${gates.map((gate,i) => `<div><b>${["I","II","III","IV","V"][i]}</b><span>${gate ? gate+" TP" : "Start"}</span></div>`).join("")}</div>
    ${trees.map(branch).join("")}
  </div>
  <footer class="talent-footer">
    <div class="talent-detail" aria-live="polite">
      <div class="talent-feature"></div>
      <div class="talent-copy"><h3><span id="talent-name"></span><small id="talent-tag"></small></h3>
        <p id="talent-description"></p>
        <p id="talent-effect"></p><p id="talent-needs"></p>
      </div>
    </div>
    <div class="talent-controls">
      <div class="talent-step"><button id="talent-minus" type="button" aria-label="Eine Stufe zurücknehmen">−</button>
      <strong id="talent-level"></strong><button id="talent-plus" type="button" aria-label="Eine Stufe vormerken">+</button></div>
      <div><span id="plan-message" role="status"></span>
        <div class="talent-actions"><button type="button" id="plan-discard">Verwerfen</button>
          <button type="button" id="plan-confirm">Bestätigen</button></div>
      </div>
    </div>
  </footer>`;
}

export function mountTalents(root, sectors, hull, signal) {
  let state = preview(sectors), selected = byId.h6, branchIndex = 0;
  root.innerHTML = panel(sectors, state.cap);
  const get = id => root.querySelector("#" + id);
  const all = selector => [...root.querySelectorAll(selector)];
  const nodes = all("[data-talent]"), lines = all("[data-from]");
  const profile = get("trial-profile"), sector = get("trial-sector"), activity = get("trial-activity");
  sector.selectedIndex = Math.max(0, sectors.findIndex(s => s.Id === "kepler-yard"));
  activity.value = "auftrag24";
  const reward = () => award(state, sectors[sector.selectedIndex], activity.value);
  const trials = i => [`${fmt(state.trials[0])} / 8.000 CR`, `${state.trials[1]}/40 · ${state.heavy}/5 schwer`, `${state.trials[2]}/15`][i];

  function detail(n) {
    const stats = progress(state), count = level(state,n.id);
    const tree = trees[n.tree], reasons = blockers(state, n, stats);
    const status = n.requires ? "Geplant" : state.pending[n.id] ? "Vorgemerkt" : count === n.max ? "Gelernt"
      : count > 0 ? "Teilweise gelernt" : reasons.length ? "Gesperrt" : stats.free ? "Lernbar" : "Kein TP frei";
    root.querySelector(".talent-footer").style.setProperty("--accent", tree.color);
    root.querySelector(".talent-feature").innerHTML = glyph(n.id);
    get("talent-name").textContent = n.name;
    get("talent-tag").textContent = [status, tree.name, "Ebene " + n.tier, n.master ? "Meistertalent" : tree.lanes[n.col]].join(" · ");
    get("talent-description").textContent = n.description;
    get("talent-effect").textContent = n.value(count,hull) + (count < n.max ? "  →  " + n.value(count+1,hull) : "");
    if (n.master && !stats.passed[n.tree]) reasons.push(tree.goal);
    get("talent-needs").textContent = reasons.join(" · ");
    get("talent-level").textContent = count + " / " + n.max;
    get("talent-minus").disabled = !state.pending[n.id];
    get("talent-plus").disabled = !canAdd(state,n,stats);
  }

  function render(note = "") {
    const stats = progress(state);
    get("talent-rank").textContent = stats.rank;
    get("talent-xp-label").textContent = stats.need ? `${fmt(stats.xp)} / ${fmt(stats.need)} EP` : `Max. · +${fmt(stats.xp)} EP`;
    const bar = root.querySelector(".xp-track");
    const percent = stats.need ? stats.xp / stats.need * 100 : 100;
    bar.setAttribute("aria-valuenow", Math.round(percent));
    bar.setAttribute("aria-valuetext", get("talent-xp-label").textContent);
    bar.firstElementChild.style.width = percent + "%";
    get("tp-free").textContent = stats.free;
    get("tp-used").textContent = `${stats.budget - stats.free} von ${stats.budget} verteilt`;
    get("trial-award").textContent = `Einsatz simulieren · +${fmt(reward())} EP`;
    all(".talent-tree").forEach((el,i) => {
      el.classList.toggle("current", i === branchIndex);
      el.querySelector(".tree-count").textContent = invested(state,i) + " TP";
      el.querySelector(".talent-trial").textContent = (stats.passed[i] ? "✓ " : "") + trees[i].trial + " · " + trials(i);
    });
    all("[data-branch]").forEach((el,i) => el.setAttribute("aria-pressed", i === branchIndex));
    for (const button of nodes) {
      const n = byId[button.dataset.talent], count = level(state, n.id);
      const ready = canAdd(state,n,stats);
      const mode = n.requires ? "planned" : state.pending[n.id] ? "pending" : count >= n.max ? "full" :
        count ? "part" : ready ? "ready" : "locked";
      const caption = { full:"Gelernt", part:"Teilweise gelernt", pending:"Vorgemerkt", planned:"Geplant",
        locked:!stats.free ? "Kein TP frei" : "Gesperrt", ready:"Lernbar" }[mode];
      button.dataset.mode = mode;
      button.setAttribute("aria-label", `${n.name}, ${count} von ${n.max}, ${caption}`);
      button.setAttribute("aria-pressed", n === selected);
      button.querySelector("b").textContent = count + "/" + n.max;
      button.querySelector(".talent-state").innerHTML = mode === "locked" ? lock : mode === "planned" ? "Geplant" :
        mode === "pending" ? "+" + state.pending[n.id] : mode === "full" ? "✓" : ready ? "+" : "";
    }
    for (const wire of lines) {
      const id = wire.dataset.from;
      wire.classList.toggle("energized", level(state,id) > 0 && !byId[wire.dataset.to].requires);
      wire.classList.toggle("planned", Boolean(byId[wire.dataset.to].requires));
    }
    get("plan-confirm").disabled = get("plan-discard").disabled = !stats.pending;
    get("plan-message").textContent = note || (stats.pending ? `${stats.pending} TP vorgemerkt` : "Klick zum Vormerken · 1 TP je Stufe");
    detail(selected);
  }
  function change(n, delta) {
    selected = n;
    branchIndex = n.tree;
    const changed = changePlan(state, n, delta);
    render(!changed && delta < 0 && state.pending[n.id] ? "Zuerst abhängige Stufen zurücknehmen" : "");
  }
  for (const button of nodes) {
    const n = byId[button.dataset.talent];
    button.onclick = () => change(n,1);
    button.onpointerenter = event => {
      if (event.pointerType === "mouse" && trial.hidden) detail(n);
    };
    button.onpointerleave = () => detail(selected);
    button.oncontextmenu = event => { event.preventDefault(); change(n,-1); };
    button.onkeydown = event => {
      if (["Backspace","Delete","-"].includes(event.key)) {
        event.preventDefault();
        change(n,-1);
      }
    };
    button.onfocus = () => { selected = n; branchIndex = n.tree; render(); };
  }
  all("[data-branch]").forEach((tab,i) => {
    tab.onclick = () => {
      branchIndex = i;
      selected = talents.find(n => n.tree === i);
      render();
    };
  });
  get("talent-minus").onclick = () => change(selected,-1);
  get("talent-plus").onclick = () => change(selected,1);
  get("plan-discard").onclick = () => { finishPlan(state,false); render("Vormerkungen verworfen"); };
  get("plan-confirm").onclick = () => { finishPlan(state,true); render("Nur für den Beispielpiloten übernommen"); };

  const trial = get("trial-panel");
  function toggle(open) {
    trial.hidden = !open;
    get("trial-open").setAttribute("aria-expanded",open);
    (open ? profile : get("trial-open")).focus();
  }
  get("trial-open").onclick = () => toggle(trial.hidden);
  get("trial-close").onclick = () => toggle(false);
  root.addEventListener("keydown", event => {
    if (event.key === "Escape" && !trial.hidden) { event.preventDefault(); toggle(false); }
  }, {signal});
  root.addEventListener("pointerdown", event => {
    if (!trial.hidden && !event.target.closest("#trial-panel, #trial-open")) toggle(false);
  }, {signal});
  get("trial-reset").onclick = profile.onchange = () => {
    state = preview(sectors,profile.value);
    get("trial-result").textContent = "Beispiel geladen · Rang " + progress(state).rank;
    render();
  };
  sector.onchange = activity.onchange = () => { get("trial-result").textContent = ""; render(); };
  get("trial-award").onclick = () => {
    const before = progress(state).rank, gain = reward();
    state.total += gain;
    const diff = progress(state).rank - before;
    get("trial-result").textContent = `+${fmt(gain)} EP · Rang ${before+diff}` + (diff ? ` · +${diff} TP` : "");
    render();
  };
  render();
}
