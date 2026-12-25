"""Arms that move like arms.

An arm that brings its hand somewhere has freedoms left: how far the elbow swings out, and how the hand is turned as
far as the task allows it. `Arm.rehearse` chooses both the way a body does: the wrist stays nearly straight, the
forearm turns no further than a forearm can, the elbow hangs low and outside the ribs. Whatever the hand touches
stays exactly where it is. Only numpy, so it can be tested without Blender.

Everything is in the axes of the body: metres, Z up, he looks along -Y, his left hand is at +X. Angles of the joints:
flex > 0 bends the wrist to the palm, aside > 0 to the thumb, roll > 0 turns the palm up (0 is thumb up),
out > 0 swings the forearm away from the belly, bent is the elbow (0 is a straight arm).
"""
import math

import numpy as np

# What a joint does without effort, and how many degrees beyond that hurt as much as a hand that is 20 degrees off.
EASY = {"flex": (-42, 26, 6.0), "aside": (-20, 9, 5.0), "roll": (-62, 62, 7.0), "out": (-72, 32, 9.0), "bent": (16, 122, 7.0)}
# Where a joint rests, and how strongly it wants to be there.
CALM = {"flex": (-12, 75.0), "aside": (-5, 55.0), "roll": (-8, 120.0), "out": (-22, 150.0)}
# Half the ribs with a jacket on them and half an arm, seen from above; the spine is a little behind the middle.
RIBS = (0.215, 0.160, 0.0)
DEG = 180 / math.pi


def dot(a, b):
    return (a * b).sum(-1)


def cross(a, b):
    return np.stack((a[..., 1] * b[..., 2] - a[..., 2] * b[..., 1], a[..., 2] * b[..., 0] - a[..., 0] * b[..., 2],
                     a[..., 0] * b[..., 1] - a[..., 1] * b[..., 0]), -1)


def unit(v):
    return v / np.maximum(np.sqrt(dot(v, v)), 1e-9)[..., None]


def spin(w):
    """Rotation matrices of rotation vectors."""
    angle = np.sqrt(dot(w, w) + 1e-18)
    x, y, z = np.moveaxis(w / angle[..., None], -1, 0)
    c, s = np.cos(angle), np.sin(angle)
    k = 1 - c
    return np.stack((np.stack((c + x * x * k, x * y * k - z * s, x * z * k + y * s), -1),
                     np.stack((y * x * k + z * s, c + y * y * k, y * z * k - x * s), -1),
                     np.stack((z * x * k - y * s, z * y * k + x * s, c + z * z * k), -1)), -2)


def swing(a, b, v):
    """The smallest turn that brings `a` onto `b`, applied to `v`."""
    axis, c = cross(a, b), dot(a, b)
    return v + cross(axis, v) + cross(axis, cross(axis, v)) / np.maximum(1 + c, 1e-6)[..., None]


def axes(first, second):
    """A right-handed frame, columns: first, the part of second across it, their product."""
    first = unit(np.asarray(first, float))
    second = np.asarray(second, float)
    second = unit(second - first * dot(first, second)[..., None])
    return np.stack((first, second, cross(first, second)), -1)


def beyond(x, low, high, soft):
    """How far x lies outside a range, with a round corner."""
    return soft * (np.logaddexp(0, (x - high) / soft) + np.logaddexp(0, (low - x) / soft))


class Goal:
    """What one arm has to do on one frame. `point` is touched by a spot `tip` metres away from the wrist, measured
    along the fingers, out of the palm and to the thumb. `chest` brings a point into the unbent body."""

    def __init__(self, shoulder, chest, point, tip, fingers, palm, elbow=(0, 0, 0), firm=1.0):
        self.shoulder, self.chest = np.asarray(shoulder, float), np.asarray(chest, float)
        self.point, self.tip, self.firm = np.asarray(point, float), np.asarray(tip, float), float(firm)
        self.fingers, self.palm, self.elbow = (np.asarray(v, float) for v in (fingers, palm, elbow))


class Arm:
    def __init__(self, side, shoulder, elbow, wrist, along, palm, across):
        self.way = -1.0 if side == "R" else 1.0
        shoulder, elbow, wrist = (np.asarray(v, float) for v in (shoulder, elbow, wrist))
        self.a, self.b = np.linalg.norm(elbow - shoulder), np.linalg.norm(wrist - elbow)
        self.hold = np.stack([np.asarray(v, float) for v in (along, palm, across)], -1)
        # The thumb is on the other side of the other hand: +1 if along x palm runs to the thumb.
        self.hand = 1.0 if dot(cross(self.hold[:, 0], self.hold[:, 1]), self.hold[:, 2]) > 0 else -1.0
        self.upper0, self.lower0 = unit(elbow - shoulder), unit(wrist - elbow)
        self.hinge0 = unit(cross(self.upper0, self.lower0))
        self.at_rest = self._angles(self.upper0[None], self.lower0[None], self.hold[None], np.eye(3))
        # The swing of the elbow is measured from here: hand in front of the belly, elbow low and a little outside.
        self.front = unit(np.array((0.0, -0.75, -0.66)))
        low = np.array((self.way * 0.42, 0.45, -0.80))
        self.low = unit(low - self.front * dot(self.front, low))

    # ------------------------------------------------------------ geometry

    def _angles(self, upper, lower, hand, trunk):
        along, palm, across = hand[..., 0], hand[..., 1], hand[..., 2]
        c = dot(upper, lower)
        inner = unit(lower * c[..., None] - upper)
        body_upper, body_lower = upper @ trunk.T, lower @ trunk.T
        down, ahead = np.array((0.0, 0.0, -1.0)), np.array((0.0, -1.0, 0.0))
        calm = swing(np.broadcast_to(down, body_upper.shape), body_upper, np.broadcast_to(ahead, body_upper.shape))
        side = unit(body_lower - body_upper * dot(body_upper, body_lower)[..., None])
        return {"flex": DEG * np.arctan2(-dot(lower, palm), dot(lower, along)),
                "aside": DEG * np.arctan2(-dot(lower, across), dot(lower, along)),
                "roll": DEG * np.arctan2(dot(palm, inner), dot(across, inner)),
                "out": -self.way * DEG * np.arctan2(dot(cross(calm, side), body_upper), dot(calm, side)),
                "bent": DEG * np.arccos(np.clip(c, -1, 1)), "upper": body_upper}

    def wanted(self, goal):
        frame = axes(goal.fingers, goal.palm)
        return np.stack((frame[:, 0], frame[:, 1], frame[:, 2] * self.hand), -1)

    def place(self, x, goal, want=None):
        """Shoulder, elbow, wrist and hand for `x`: three numbers that turn the hand, one that swings the elbow."""
        want = self.wanted(goal) if want is None else want
        # Turned in the right-handed frame, or the thumb axis of one hand would be mirrored.
        flip = np.array((1.0, 1.0, self.hand))
        hand = ((want * flip) @ spin(x[..., :3])) * flip
        wrist = goal.point - hand @ goal.tip
        line = wrist - goal.shoulder
        far = np.sqrt(dot(line, line))
        line = line / far[..., None]
        near = np.clip(far, 1.02 * abs(self.a - self.b), 0.999 * (self.a + self.b))
        along = (self.a ** 2 - self.b ** 2 + near ** 2) / (2 * near)
        high = np.sqrt(np.maximum(self.a ** 2 - along ** 2, 1e-8))
        low = swing(np.broadcast_to(self.front, line.shape), line, np.broadcast_to(self.low, line.shape))
        out = low * np.cos(x[..., 3:4]) + cross(line, low) * np.sin(x[..., 3:4])
        elbow = goal.shoulder + line * along[..., None] + out * high[..., None]
        wrist = goal.shoulder + line * near[..., None]
        return elbow, wrist, hand, far / (self.a + self.b), out

    def judge(self, x, goal, want=None):
        """What an arm feels: one column for every complaint. Their squares add up."""
        elbow, wrist, hand, far, out = self.place(x, goal, want)
        upper, lower = (elbow - goal.shoulder) / self.a, (wrist - elbow) / self.b
        angle = self._angles(upper, lower, hand, goal.chest[:3, :3])
        parts = [goal.firm * x[..., k] / 0.35 for k in range(3)]
        for name, (low, high, hurts) in EASY.items():
            parts.append(beyond(angle[name], low, high, 0.35 * hurts) / hurts)
        for name, (calm, wide) in CALM.items():
            parts.append((angle[name] - calm) / wide)
        body = angle["upper"]
        aside, back, up = body[..., 0] * self.way, body[..., 1], body[..., 2]
        parts += [beyond(up, -9, 0.0, 0.05) / 0.11, beyond(aside, -0.12, 0.60, 0.04) / 0.10, beyond(back, -9, 0.42, 0.04) / 0.10,
                  0.55 * (upper[..., 2] + 1), (aside - 0.20) / 0.95, beyond(far, -9, 0.965, 0.004) / 0.008]
        # The ribs are in the way of the elbow, of the forearm and of the wrist.
        for spot in (elbow, 0.45 * elbow + 0.55 * wrist, wrist):
            inside = spot @ goal.chest[:3, :3].T + goal.chest[:3, 3]
            ring = np.sqrt((inside[..., 0] / RIBS[0]) ** 2 + ((inside[..., 1] - RIBS[2]) / RIBS[1]) ** 2 + 1e-9)
            tall = 1 / (1 + np.exp(np.clip((inside[..., 2] - 1.42) / 0.02, -30, 30)))
            parts.append(tall * beyond(ring, 1.0, 99, 0.02) / 0.05)
        if np.any(goal.elbow):
            hint = unit(goal.elbow)
            parts += [(out[..., k] - hint[k]) * 0.8 for k in range(3)]
        return np.stack(parts, -1)

    # ------------------------------------------------------------ choice

    def settle(self, goal, starts, rounds=14):
        """Walks from every start to the next comfortable place. Returns places and what they cost."""
        want = self.wanted(goal)
        x = np.array(starts, float)
        r = self.judge(x, goal, want)
        cost, damp = dot(r, r), np.full(len(x), 0.02)
        step = 1e-4
        for _ in range(rounds):
            nudged = np.repeat(x[:, None], 4, 1) + step * np.eye(4)
            slope = np.moveaxis((self.judge(nudged, goal, want) - r[:, None]) / step, 1, -1)
            square = np.einsum("nri,nrj->nij", slope, slope)
            pull = np.einsum("nri,nr->ni", slope, r)
            heavy = square + damp[:, None, None] * (np.eye(4) + square * np.eye(4))
            move = -np.linalg.solve(heavy, pull[..., None])[..., 0]
            move *= np.minimum(1, 0.5 / np.maximum(np.abs(move).max(-1), 1e-9))[:, None]
            tried = self.judge(x + move, goal, want)
            now = dot(tried, tried)
            good = now < cost
            x[good], r[good], cost[good] = (x + move)[good], tried[good], now[good]
            damp = np.where(good, damp * 0.35, damp * 5)
            if np.all(np.abs(move).max(-1) < 1e-4):
                break
        return x, cost

    STARTS = np.array([(w[0], w[1], w[2], math.radians(s)) for s in range(-120, 121, 30)
                       for w in ((0, 0, 0), (0.6, 0, 0), (-0.6, 0, 0), (0, 0.5, 0), (0, -0.5, 0), (0, 0, 0.5), (0, 0, -0.5))])

    def options(self, goal, more=None, count=6, keep=4):
        """The best places for the arm that differ from each other."""
        r = self.judge(self.STARTS, goal)
        starts = self.STARTS[np.argsort(dot(r, r))[:count]]
        x, cost = self.settle(goal, starts if more is None else np.concatenate((more, starts)))
        places, prices = [], []
        for k in np.argsort(cost):
            if all(np.abs(x[k] - p).max() > 0.06 for p in places):
                places.append(x[k])
                prices.append(cost[k])
        return np.array(places[:keep]), np.array(prices[:keep])

    def rehearse(self, goals, smooth=1.6):
        """One way through all frames that never jumps. Returns `x` for every goal."""
        seen, before = [], None
        for goal in goals:
            places, prices = self.options(goal, before, 6 if before is None else 3)
            seen.append((places, prices))
            before = places
        total, came = [seen[0][1]], []
        for (old, _), (new, price) in zip(seen, seen[1:]):
            step = np.abs(new[:, None] - old[None]).max(-1)
            toll = (step / 0.12) ** 2 + np.where(step > 0.45, 1e4, 0.0)
            way = total[-1][None] + toll
            came.append(way.argmin(1))
            total.append(price + way.min(1))
        k = int(total[-1].argmin())
        path = [k]
        for back in reversed(came):
            k = int(back[k])
            path.append(k)
        x = np.array([places[k] for (places, _), k in zip(seen, reversed(path))])
        if len(x) > 2 and smooth:
            reach = int(3 * smooth) + 1
            weight = np.exp(-0.5 * (np.arange(-reach, reach + 1) / smooth) ** 2)
            wide = np.concatenate((np.repeat(x[:1], reach, 0), x, np.repeat(x[-1:], reach, 0)))
            x = np.stack([np.convolve(wide[:, i], weight / weight.sum(), "valid") for i in range(4)], -1)
        return x

    # ------------------------------------------------------------ result

    def report(self, x, goal):
        """The joint angles in degrees, and by how many metres the arm is too short."""
        elbow, wrist, hand, far, _ = self.place(np.asarray(x)[None], goal)
        angle = self._angles((elbow - goal.shoulder) / self.a, (wrist - elbow) / self.b, hand, goal.chest[:3, :3])
        told = {name: float(angle[name][0]) for name in EASY}
        told["short"] = float(max(0.0, far[0] - 0.999) * (self.a + self.b))
        told["off"] = float(DEG * np.linalg.norm(np.asarray(x)[:3]))
        return told

    def turns(self, x, goal):
        """World rotations of upper arm, elbow half of it, forearm, its wrist half and hand, as 3x3 matrices that act
        on the sculpted body. The elbow bends about its own hinge, and a turned hand turns the forearm along."""
        elbow, wrist, hand, _, _ = self.place(np.asarray(x)[None], goal)
        upper, lower, hand = unit(elbow[0] - goal.shoulder), unit(wrist[0] - elbow[0]), hand[0]
        hinge = unit(cross(upper, lower))
        whole = axes(upper, hinge) @ axes(self.upper0, self.hinge0).T
        # Near the shoulder the sleeve follows only part of the turn.
        short = np.stack([swing(self.upper0, upper, e) for e in np.eye(3)], -1)
        twist = short.T @ whole
        angle = 2 * math.atan2(dot(np.array((twist[2, 1] - twist[1, 2], twist[0, 2] - twist[2, 0], twist[1, 0] - twist[0, 1])), self.upper0) / 2,
                               1 + max(-1.0, min(1.0, (np.trace(twist) - 1) / 2)))
        first = short @ spin(self.upper0 * angle * 0.45)
        fore = axes(lower, hinge) @ axes(self.lower0, self.hinge0).T
        told = self._angles(upper[None], lower[None], hand[None], goal.chest[:3, :3])
        roll = math.radians(float(told["roll"][0]) - float(self.at_rest["roll"][0]))
        roll = (roll + math.pi) % math.tau - math.pi
        # Turning the palm up is a right-handed turn about one forearm and a left-handed one about the other.
        way = self.hand
        return first, whole, fore @ spin(self.lower0 * way * roll * 0.18), fore @ spin(self.lower0 * way * roll * 0.74), hand @ self.hold.T
