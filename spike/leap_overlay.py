# /// script
# requires-python = "==3.12.*"
# dependencies = ["cffi", "pycaw"]
# ///
"""THROWAWAY SPIKE: gesture overlay for the Leap Motion Controller.

Run:       uv run spike/leap_overlay.py
Selftest:  uv run spike/leap_overlay.py --selftest
Stop:      Ctrl+C in the terminal.

Needs the Ultraleap tracking service (Hyperion) running. Python is pinned to
3.12 because the SDK ships its Python module prebuilt for 3.12 only.
"""
import ctypes
import sys
import time
import tkinter as tk
from types import SimpleNamespace

# ---- tuning knobs (hand positions are millimetres, measured from the device) ----
HOLD_TO_OPEN_S = 0.5     # open palm must stay still this long to open the overlay
STILL_SPEED = 90         # mm/s; below this the palm counts as "still"
REOPEN_COOLDOWN_S = 1.5  # after closing, wait this long before it can reopen
HAND_LOST_S = 0.5        # overlay closes when no hand is seen for this long
GRAB_ON = 0.95           # fist: closes the overlay, or scrolls when it is closed
PINCH_ON, PINCH_OFF = 0.8, 0.5
PINCH_MAX_GRAB = 0.7     # a fist also reads as a pinch; ignore pinches above this grab
PINCH_CONFIRM_S = 0.12   # pinch must last this long, so a closing fist does not select
REACH_X = 60             # mm of hand travel from where it opened to the panel's side edge;
REACH_Y = 40             # same for top/bottom. Smaller = faster pointer, but more jitter
SMOOTHING = 0.35         # 0..1; higher follows the hand faster but jitters more
SCROLL_GAIN = 10         # wheel units per mm of fist travel (120 = one wheel notch)
# Only hands inside this box above the device count. The tracker also reports
# low-confidence "fists" far off to the side (measured at x=350, z=370), and
# those caused scrolling with no hand over the sensor.
ZONE_X, ZONE_Z = 160, 160  # max mm sideways / front-back from the device centre
ZONE_Y = (80, 450)         # min and max mm above the device

PANEL_W, PANEL_H = 880, 400
VK_WIN, VK_CTRL, VK_SHIFT, VK_TAB = 0x5B, 0x11, 0x10, 0x09
TILES = [
    ("Play / Pause", (0xB3,)),
    ("Next track", (0xB0,)),
    ("Mute", (0xAD,)),
    ("Screenshot", (VK_WIN, VK_SHIFT, 0x53)),
    ("Task view", (VK_WIN, VK_TAB)),
    ("Show desktop", (VK_WIN, 0x44)),
    ("Previous tab", (VK_CTRL, VK_SHIFT, VK_TAB)),
    ("Next tab", (VK_CTRL, VK_TAB)),
]
TILE_RECTS = [(24 + c * 212, 24 + r * 126, 24 + c * 212 + 196, 24 + r * 126 + 110)
              for r in range(2) for c in range(4)]
SLIDER = (24, 292, PANEL_W - 24, 340)


def to_panel(hand, origin):
    """The spot where the hand opened the overlay maps to the panel centre."""
    fx = 0.5 + (hand.x - origin[0]) / (2 * REACH_X)
    fy = 0.5 + (hand.y - origin[1]) / (2 * REACH_Y)
    clamp = lambda v: min(1.0, max(0.0, v))
    return clamp(fx) * PANEL_W, (1 - clamp(fy)) * PANEL_H


class Gestures:
    """Turns hand frames into events. No UI or OS calls, so --selftest can drive it."""

    def __init__(self):
        self.open = False
        self.still_since = self.lost_since = self.pinch_since = None
        self.cooldown_until = 0.0
        self.fist_latched = False   # fist must relax before it can scroll again
        self.pinching = False
        self.last_y = None
        self.cursor = None

    def update(self, hand, now):
        return self._update_open(hand, now) if self.open else self._update_idle(hand, now)

    def _update_idle(self, hand, now):
        if hand is None:
            self.still_since = self.last_y = None
            return []
        if hand.grab < 0.5:
            self.fist_latched = False
        if hand.grab > GRAB_ON and not self.fist_latched:
            self.still_since = None
            moved = 0 if self.last_y is None else hand.y - self.last_y
            self.last_y = hand.y
            return [("scroll", moved)] if moved else []
        self.last_y = None
        palm_open = (hand.grab < 0.3 and hand.pinch < 0.4 and hand.normal_y < -0.6
                     and hand.speed < STILL_SPEED and now >= self.cooldown_until)
        if not palm_open:
            self.still_since = None
            return []
        self.still_since = self.still_since or now
        if now - self.still_since < HOLD_TO_OPEN_S:
            return []
        self.open, self.still_since, self.origin = True, None, (hand.x, hand.y)
        self.cursor = to_panel(hand, self.origin)
        return [("open", self.cursor)]

    def _close(self, now, by_fist):
        self.open = self.pinching = False
        self.lost_since = self.pinch_since = None
        self.fist_latched = by_fist
        self.cooldown_until = now + REOPEN_COOLDOWN_S
        return [("close", None)]

    def _update_open(self, hand, now):
        if hand is None:
            self.lost_since = self.lost_since or now
            return self._close(now, False) if now - self.lost_since > HAND_LOST_S else []
        self.lost_since = None
        if hand.grab > GRAB_ON:
            return self._close(now, True)
        tx, ty = to_panel(hand, self.origin)
        cx, cy = self.cursor
        self.cursor = (cx + (tx - cx) * SMOOTHING, cy + (ty - cy) * SMOOTHING)
        events = [("cursor", self.cursor)]
        if self.pinching and hand.pinch < PINCH_OFF:
            self.pinching = False
            events.append(("pinch_up", None))
        wants_pinch = hand.pinch > PINCH_ON and hand.grab < PINCH_MAX_GRAB
        if not wants_pinch or self.pinching:
            self.pinch_since = None
            return events
        self.pinch_since = self.pinch_since or now
        if now - self.pinch_since >= PINCH_CONFIRM_S:
            self.pinching, self.pinch_since = True, None
            events.append(("pinch_down", self.cursor))
        return events


def selftest():
    def hand(x=0, y=220, speed=0, grab=0.0, pinch=0.0, normal_y=-1.0):
        return SimpleNamespace(x=x, y=y, speed=speed, grab=grab, pinch=pinch, normal_y=normal_y)

    def run(g, frames, t0=0.0):
        out = []
        for i, h in enumerate(frames):
            out += [name for name, _ in g.update(h, t0 + i * 0.02)]
        return out

    g = Gestures()
    assert "open" not in run(g, [hand(speed=400)] * 50), "a moving hand must not open"
    assert "open" in run(g, [hand()] * 40, 10), "a still open palm opens"
    assert "pinch_down" in run(g, [hand(pinch=1.0, grab=0.2)] * 10, 20), "pinch selects"
    assert "pinch_up" in run(g, [hand()] * 3, 21)
    fist = run(g, [hand(pinch=1.0, grab=1.0)] * 10, 22)
    assert fist == ["close"], f"a fist closes and never selects: {fist}"
    assert "scroll" not in run(g, [hand(y=220 + i, grab=1.0) for i in range(10)], 23), \
        "the closing fist must relax before it scrolls"
    run(g, [hand()], 24)
    assert "scroll" in run(g, [hand(y=220 + i, grab=1.0) for i in range(10)], 30), "fist scrolls"
    g = Gestures()
    run(g, [hand()] * 40)
    assert "close" in run(g, [None] * 40, 5), "losing the hand closes"
    print("selftest ok")


# ---- Windows glue ----
user32 = ctypes.windll.user32


def tap(keys):
    for vk in keys:
        user32.keybd_event(vk, 0, 0, 0)
    for vk in reversed(keys):
        user32.keybd_event(vk, 0, 2, 0)


def wheel(units):
    user32.mouse_event(0x0800, 0, 0, int(units), 0)


def speaker_volume():
    from pycaw.pycaw import AudioUtilities, IAudioEndpointVolume
    device = AudioUtilities.GetSpeakers()
    if hasattr(device, "EndpointVolume"):
        return device.EndpointVolume
    from comtypes import CLSCTX_ALL
    raw = device.Activate(IAudioEndpointVolume._iid_, CLSCTX_ALL, None)
    return ctypes.cast(raw, ctypes.POINTER(IAudioEndpointVolume))


class LeapReader:
    def __init__(self):
        sys.path.insert(0, r"C:\Program Files\Ultraleap\LeapSDK")
        from leapc_cffi import ffi, libleapc
        self.lib = libleapc
        handle = ffi.new("LEAP_CONNECTION*")
        if libleapc.LeapCreateConnection(ffi.NULL, handle) or libleapc.LeapOpenConnection(handle[0]):
            raise RuntimeError("Could not connect to the Ultraleap tracking service")
        self.conn = handle[0]
        self.msg = ffi.new("LEAP_CONNECTION_MESSAGE*")

    def latest(self):
        """Drain queued events. Returns (got_frame, hand or None) for the newest frame."""
        lib, got, hand = self.lib, False, None
        for _ in range(50):
            if lib.LeapPollConnection(self.conn, 0, self.msg) != 0:
                break
            if self.msg.type == lib.eLeapEventType_Connection:
                lib.LeapSetPolicyFlags(self.conn, lib.eLeapPolicyFlag_BackgroundFrames, 0)
            if self.msg.type != lib.eLeapEventType_Tracking:
                continue
            frame = self.msg.tracking_event
            got, hand = True, None
            for i in range(frame.nHands):
                h = frame.pHands[i]
                p, v = h.palm.position, h.palm.velocity
                if abs(p.x) > ZONE_X or abs(p.z) > ZONE_Z or not ZONE_Y[0] <= p.y <= ZONE_Y[1]:
                    continue
                hand = SimpleNamespace(
                    x=p.x, y=p.y, speed=(v.x ** 2 + v.y ** 2 + v.z ** 2) ** 0.5,
                    grab=h.grab_strength, pinch=h.pinch_strength, normal_y=h.palm.normal.y)
        return got, hand


class Overlay:
    def __init__(self):
        self.root = root = tk.Tk()
        root.overrideredirect(True)
        root.attributes("-topmost", True, "-alpha", 0.93)
        x = (root.winfo_screenwidth() - PANEL_W) // 2
        y = root.winfo_screenheight() - PANEL_H - 120
        root.geometry(f"{PANEL_W}x{PANEL_H}+{x}+{y}")
        self.canvas = c = tk.Canvas(root, width=PANEL_W, height=PANEL_H, bg="#16181d",
                                    highlightthickness=0)
        c.pack()
        self.tiles = []
        for (label, _), (x0, y0, x1, y1) in zip(TILES, TILE_RECTS):
            self.tiles.append(c.create_rectangle(x0, y0, x1, y1, fill="#262a33", outline=""))
            c.create_text((x0 + x1) / 2, (y0 + y1) / 2, text=label, fill="#e8eaf0",
                          font=("Segoe UI", 14))
        sx0, sy0, sx1, sy1 = SLIDER
        c.create_text(sx0, sy0 - 14, text="Volume", fill="#9aa0ad", anchor="w", font=("Segoe UI", 11))
        c.create_rectangle(sx0, sy0, sx1, sy1, fill="#262a33", outline="")
        self.slider_fill = c.create_rectangle(sx0, sy0, sx0, sy1, fill="#4c8dff", outline="")
        self.status = c.create_text(PANEL_W / 2, PANEL_H - 22, fill="#9aa0ad", font=("Segoe UI", 10),
                                    text="Pinch a tile to press it. Pinch and drag the slider. Fist or move away to close.")
        self.cursor = c.create_oval(0, 0, 0, 0, outline="#ffffff", width=3)
        root.update_idletasks()
        # The overlay must never take keyboard focus, or shortcuts would go to it
        # instead of the app being used. So: no-activate, click-through, tool window.
        self.hwnd = int(root.frame(), 16)
        style = user32.GetWindowLongW(self.hwnd, -20)
        user32.SetWindowLongW(self.hwnd, -20, style | 0x08000000 | 0x00000020 | 0x00080000 | 0x00000080)
        self.show(False)

    def show(self, visible):
        user32.ShowWindow(self.hwnd, 4 if visible else 0)  # 4 = show without activating

    def hover(self, pos):
        x, y = pos
        hit = next((i for i, (x0, y0, x1, y1) in enumerate(TILE_RECTS)
                    if x0 <= x <= x1 and y0 <= y <= y1), None)
        for i, item in enumerate(self.tiles):
            self.canvas.itemconfig(item, fill="#3b4252" if i == hit else "#262a33")
        self.canvas.coords(self.cursor, x - 12, y - 12, x + 12, y + 12)
        return hit

    def on_slider(self, pos):
        return SLIDER[1] - 20 <= pos[1] <= SLIDER[3] + 20

    def set_slider(self, level):
        sx0, sy0, sx1, sy1 = SLIDER
        self.canvas.coords(self.slider_fill, sx0, sy0, sx0 + (sx1 - sx0) * level, sy1)

    def flash(self, index):
        self.canvas.itemconfig(self.tiles[index], fill="#4c8dff")


class App:
    def __init__(self, smoke=False):
        self.leap = LeapReader()
        self.volume = speaker_volume()
        self.ui = Overlay()
        self.gestures = Gestures()
        self.dragging = False
        self.scroll_carry = 0.0
        if smoke:
            self._smoke()
        self.ui.root.after(8, self.tick)

    def _smoke(self):
        before = user32.GetForegroundWindow()
        self.handle("open", (300, 200))
        self.ui.root.update()
        print("smoke: overlay shown, focus kept:", user32.GetForegroundWindow() == before,
              "| volume now:", round(self.volume.GetMasterVolumeLevelScalar(), 2))
        self.ui.root.after(4000, self.ui.root.destroy)

    def tick(self):
        got, hand = self.leap.latest()
        if got:
            for name, data in self.gestures.update(hand, time.monotonic()):
                self.handle(name, data)
        self.ui.root.after(8, self.tick)

    def handle(self, name, data):
        ui = self.ui
        if name == "scroll":
            # Fist up pulls the page up, like dragging it. Windows scrolls the window
            # under the mouse pointer, not the focused one.
            self.scroll_carry -= data * SCROLL_GAIN
            whole = int(self.scroll_carry)
            self.scroll_carry -= whole
            if whole:
                wheel(whole)
        elif name == "open":
            ui.set_slider(self.volume.GetMasterVolumeLevelScalar())
            ui.hover(data)
            ui.show(True)
        elif name == "close":
            self.dragging = False
            ui.show(False)
        elif name == "cursor":
            ui.hover(data)
            if self.dragging:
                level = min(1.0, max(0.0, (data[0] - SLIDER[0]) / (SLIDER[2] - SLIDER[0])))
                self.volume.SetMasterVolumeLevelScalar(level, None)
                ui.set_slider(level)
        elif name == "pinch_down":
            hit = ui.hover(data)
            if hit is not None:
                ui.flash(hit)
                tap(TILES[hit][1])
            elif ui.on_slider(data):
                self.dragging = True
        elif name == "pinch_up":
            self.dragging = False
        if name in ("open", "close", "pinch_down"):
            print(name, flush=True)


if __name__ == "__main__":
    if "--selftest" in sys.argv:
        selftest()
        sys.exit()
    app = App(smoke="--smoke" in sys.argv)
    print("Running. Hold an open palm still over the device to open the overlay. Ctrl+C to stop.", flush=True)
    try:
        app.ui.root.mainloop()
    except KeyboardInterrupt:
        pass
