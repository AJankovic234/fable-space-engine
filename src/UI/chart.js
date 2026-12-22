import { mountTalents } from "./talent-ui.js";

// All destinations, orders and prices are owned by StarMap.fs. The camera only
// moves their common coordinate plane, so the SVG and buttons stay registered.
const byId = id => document.getElementById(id);
const position = button => [parseFloat(button.style.left) / 100, parseFloat(button.style.top) / 100];
// A planned system has a smaller footprint than a destination with a dossier.
const chartScale = (active, planned) => Math.min(1, Math.sqrt(10 / (active + planned / 2)));

// cuts: gate links where a freight line stands still (Situations.chart), drawn dashed.
export function drawLinks(buttons, edges, path, cuts = []) {
  const links = byId("star-map-links");
  const stages = new Map(Array.from(path, (port, leg) => [port, leg]));
  const lines = [], route = [];
  for (let [a, b] of edges) {
    const delta = stages.get(b) - stages.get(a);
    const active = Math.abs(delta) === 1;
    if (delta === -1) [a, b] = [b, a];
    const [x, y] = position(buttons[a]), [u, v] = position(buttons[b]);
    // Offset the midpoint (including its gate) around the outer ports' labels.
    const rim = [buttons[a].dataset.port, buttons[b].dataset.port];
    let bendX = 0, bendY = 0;
    if (rim.includes("schleierpass") && rim.includes("kaltstrom")) bendX = -85;
    if (rim.includes("schleierpass") && rim.includes("wracksaum")) bendY = 74;
    if (rim.includes("kaltstrom") && rim.includes("aether-relay")) bendY = -54;
    if (rim.includes("morgenlicht-bastion") && rim.includes("nordermuend")) {
      bendX = 97;
      bendY = -55;
    }
    const cx = (x + u)*500 + bendX, cy = (y + v)*500 + bendY;
    const line = document.createElementNS(links.namespaceURI, "path");
    line.setAttribute("d", `M${x*1000} ${y*1000} Q${cx+bendX} ${cy+bendY} ${u*1000} ${v*1000}`);
    if (cuts.some(([p, q]) => (p === a && q === b) || (p === b && q === a))) line.classList.add("cut");
    if (active) {
      line.classList.add("course-line");
      const pulse = line.cloneNode();
      pulse.classList.add("course-pulse");
      route.push(line, pulse);
    } else {
      lines.push(line);
    }
    const gate = document.createElementNS(links.namespaceURI, "path");
    gate.setAttribute("d", `M${cx} ${cy-6} l4 6 -4 6 -4 -6z`);
    gate.setAttribute("class", active ? "gate lit" : "gate");
    (active ? route : lines).push(gate);
  }
  links.replaceChildren(...lines, ...route);
}

// At overview scale the full network always fits. Zoom around the pointer or
// focused world, then keep every edge of the chart within reach.
export function camera(width, height, zoom, x, y) {
  const k = Math.max(1, Math.min(3, zoom));
  const bound = (offset, size) => Math.min(0, Math.max((1 - k) * size, offset));
  return { k, x: bound(x, width), y: bound(y, height) };
}

// Kept outside #star-map-nodes so a preview can never become a course or waypoint.
function showPlanned(positions, active, listen) {
  const layer = byId("chart-planned"), toggle = byId("chart-toggle-planned");
  toggle.hidden = !positions.length;
  const key = document.querySelector(".chart-planned-key");
  key.hidden = toggle.hidden;
  key.querySelector("b").textContent = "◌ S-" + (active + 1);
  toggle.querySelector("span").textContent = positions.length + " geplant";
  layer.replaceChildren(...positions.map(([x, y], i) => {
    const number = active + i + 1;
    const marker = document.createElement("button");
    marker.type = "button";
    marker.className = "chart-future";
    marker.style.left = x + "%";
    marker.style.top = y + "%";
    marker.dataset.side = x > 50 ? "right" : "left";
    marker.setAttribute("aria-label", `Sektor ${number} · in Planung, kein Sprungtor`);
    marker.innerHTML = `<i aria-hidden="true"></i><span>S-${number}</span><small>In Planung<br>Kein Sprungtor</small>`;
    listen(marker, "click", () => marker.focus({ preventScroll: true }));
    return marker;
  }));
  listen(toggle, "click", () => {
    layer.hidden = !layer.hidden;
    toggle.setAttribute("aria-pressed", String(!layer.hidden));
  });
}

export function mountChart(root, skills, trading, refresh, sectors, hull, planned = []) {
  const controller = new AbortController();
  const listen = (element, type, fn, options) =>
    element.addEventListener(type, fn, { ...options, signal: controller.signal });
  const viewport = byId("chart-viewport"), space = byId("chart-space");
  const nodes = [...byId("star-map-nodes").children];
  showPlanned(planned, nodes.length, listen);
  const density = chartScale(nodes.length, planned.length);
  const selected = () => nodes.find(b => b.getAttribute("aria-pressed") === "true");
  const tabs = [...root.querySelectorAll(".chart-tabs button")];
  const key = root.querySelector(".chart-key");
  const map = byId("chart-panel");
  const talents = byId("talent-panel");
  const zoomIn = byId("chart-in"), zoomOut = byId("chart-out"), fit = byId("chart-fit");
  let view = { k: 1, x: 0, y: 0 };
  function move(scale, left, top) {
    view = camera(viewport.clientWidth, viewport.clientHeight, scale, left, top);
    space.style.transform = `translate(${view.x}px, ${view.y}px)`;
    space.style.width = space.style.height = view.k * 100 + "%";
    viewport.classList.toggle("zoomed", view.k > 1);
    space.style.setProperty("--scale", density * (1 + (view.k - 1) * .34));
    space.classList.toggle("compact", density * view.k < 1);
    fit.textContent = Math.round(view.k * 100) + " %";
    zoomIn.disabled = view.k >= 3;
    zoomOut.disabled = view.k <= 1;
  }
  function zoom(delta, x, y) {
    const k = Math.min(3, Math.max(1, view.k + delta));
    move(k, x - (x - view.x) * k / view.k, y - (y - view.y) * k / view.k);
  }
  function center(button, k = view.k) {
    const [x, y] = position(button);
    const height = viewport.clientHeight, width = viewport.clientWidth;
    const plane = button.parentElement;
    const top = plane.offsetTop, margins = space.offsetHeight - plane.offsetHeight;
    move(k, width * (.5 - k*x), height/2 - top - (k*height - margins)*y);
  }
  const resize = new ResizeObserver(() => {
    if (!map.hidden) move(view.k, view.x, view.y);
  });
  resize.observe(viewport);
  listen(fit, "click", () => move(1, 0, 0));
  listen(zoomIn, "click", () => center(selected(), Math.min(3, view.k + .5)));
  listen(zoomOut, "click", () => center(selected(), Math.max(1, view.k - .5)));
  listen(byId("chart-home"), "click", () => {
    const home = nodes.find(b => b.hasAttribute("data-current"));
    home.click();
    center(home);
  });
  listen(viewport, "wheel", event => {
    if (event.ctrlKey || !event.deltaY) return;
    event.preventDefault();
    const rect = viewport.getBoundingClientRect();
    zoom(-Math.sign(event.deltaY)*.25, event.clientX - rect.left, event.clientY - rect.top);
  }, { passive: false });
  let drag;
  listen(viewport, "pointerdown", event => {
    key.open = false;
    if (view.k === 1 || event.button !== 0 || !event.isPrimary) return;
    drag = { id: event.pointerId, x: event.clientX, y: event.clientY, start: view };
  });
  listen(viewport, "pointermove", event => {
    if (drag?.id !== event.pointerId) return;
    const dx = event.clientX - drag.x, dy = event.clientY - drag.y;
    if (!viewport.hasPointerCapture(drag.id)) {
      if (Math.hypot(dx, dy) < 5) return;
      viewport.setPointerCapture(drag.id);
      viewport.classList.add("dragging");
    }
    move(view.k, drag.start.x + dx, drag.start.y + dy);
  });
  function drop(event) {
    if (drag?.id !== event.pointerId) return;
    viewport.classList.remove("dragging");
    drag = null;
  }
  listen(window, "pointerup", drop);
  listen(window, "pointercancel", drop);
  listen(viewport, "focusin", event => {
    if (event.target.matches(".chart-future:focus-visible") ||
        (nodes.includes(event.target) && (event.target.matches(":focus-visible") || !drag))) center(event.target);
  });

  function show(tab) {
    key.open = false;
    if (tab.id === "chart-talents" && !talents.childElementCount) {
      mountTalents(talents, sectors, hull, controller.signal);
    }
    for (const button of tabs) {
      button.setAttribute("aria-pressed", String(button === tab));
      byId(button.getAttribute("aria-controls")).hidden = button !== tab;
    }
  }
  byId("chart-tab").hidden = !trading;
  for (const tab of tabs) listen(tab, "click", () => {
    show(tab);
    if (!map.hidden) refresh(); // A newly learned skill can change prices.
  });
  const directions = { ArrowLeft: [-1,0], ArrowUp: [0,-1], ArrowRight: [1,0], ArrowDown: [0,1] };
  listen(root, "keydown", event => {
    event.stopPropagation();
    if (event.code === "F7") {
      event.preventDefault();
      if (!event.repeat) root.close();
    } else if (!map.hidden && !event.target.matches("select") && !event.ctrlKey && !event.metaKey) {
      if (event.key === "+" || event.key === "-") {
        event.preventDefault();
        (event.key === "+" ? zoomIn : zoomOut).click();
      }
      if (!nodes.includes(event.target) || !directions[event.key]) return;
      event.preventDefault();
      const [dx, dy] = directions[event.key];
      const current = position(event.target);
      let best = Infinity, next;
      for (const node of nodes) {
        const [u, v] = position(node);
        const x = (u - current[0]) * viewport.clientWidth;
        const y = (v - current[1]) * viewport.clientHeight;
        const forward = dx*x + dy*y, side = Math.abs(dx*y - dy*x);
        if (forward > 0 && forward + side*2 < best) {
          best = forward + side*2;
          next = node;
        }
      }
      if (next) {
        next.focus({ preventScroll: true });
        next.click();
      }
    }
  });
  listen(root, "close", () => {
    controller.abort();
    talents.replaceChildren();
    resize.disconnect();
    viewport.classList.remove("dragging");
  });
  show(byId(skills ? "chart-skills" : "chart-tab"));
  root.showModal();
  move(1, 0, 0);
  root.querySelectorAll(".chart-page, .chart-detail, .chart-panel").forEach(el => el.scrollTop = 0);
  (skills ? byId("chart-skills") : selected()).focus({ preventScroll: true });
}
