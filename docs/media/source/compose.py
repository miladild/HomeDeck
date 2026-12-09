"""Builds a captioned MP4 (and optionally a GIF) from raw captures.

Usage: python compose.py spec.json

spec keys
  layout   "pc+phone" | "tablet+pc" | "terminal" | "cards"
  out      output mp4, gif  optional output gif
  pc, phone, term   input captures (layout dependent)
  marks    json list of {t, text}: a caption starts at t and lasts until the next mark (or the end)
  masks    json list of {x,y,w,h,t0,t1,text}: replaces text in the PC capture (pixels of the capture)
  segments terminal only: [{"from":s,"to":e,"speed":n}] kept parts of the capture, in order
  trim     [start,end] seconds of the composed timeline to keep
"""
import json, subprocess, sys, tempfile, os
from pathlib import Path
from PIL import Image

BG = "0x0C0C0E"; BORDER = "0x2A2A30"
FONT = "C\\:/Windows/Fonts/seguisb.ttf"; MONO = "C\\:/Windows/Fonts/consola.ttf"
UI = "C\\:/Windows/Fonts/segoeui.ttf"; BOLD = FONT
W, H = 1280, 720
tmp = Path(tempfile.mkdtemp(prefix="compose_"))

def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode: sys.exit("ffmpeg failed:\n" + r.stderr[-2500:])

def probe(path):
    out = subprocess.run(["ffprobe","-v","error","-select_streams","v:0","-show_entries","stream=width,height:format=duration",
                          "-of","json",path], capture_output=True, text=True).stdout
    j = json.loads(out); return j["streams"][0]["width"], j["streams"][0]["height"], float(j["format"]["duration"])

def textfile(text):
    p = tmp / f"t{len(list(tmp.iterdir()))}.txt"; p.write_text(text, encoding="utf-8"); return str(p).replace("\\","/").replace(":","\\:")

def captions(marks, end, size=34, y=30, x="(w-text_w)/2"):
    parts = []
    for i, m in enumerate(marks):
        t1 = marks[i+1]["t"] if i+1 < len(marks) else end + 1
        parts.append(f"drawtext=fontfile='{FONT}':textfile='{textfile(m['text'])}':fontcolor=white:fontsize={size}:x={x}:y={y}"
                     f":enable='between(t,{m['t']},{t1})'")
    return parts

def sample_color(video, x, y, t):
    png = tmp / "s.png"
    run(["ffmpeg","-y","-ss",str(t),"-i",video,"-frames:v","1",str(png)])
    r,g,b = Image.open(png).convert("RGB").getpixel((max(0,int(x)), int(y)))
    return f"0x{r:02X}{g:02X}{b:02X}"

def mask_filters(masks, src):
    """Covers text in a capture with replacement text. Coordinates are pixels of that capture, times are its own clock."""
    parts = []
    for m in masks:
        fill = sample_color(src, m["x"]-3, m["y"]+m["h"]/2, m["t0"]+0.3)
        en = f"between(t,{m['t0']},{m['t1']})"; pad = 3
        parts.append(f"drawbox=x={m['x']-pad}:y={m['y']-pad}:w={m['w']+2*pad}:h={m['h']+2*pad}:color={fill}:t=fill:enable='{en}'")
        font = BOLD if m.get("bold") else (MONO if m.get("font") == "mono" else UI)
        size = m.get("size") or max(11, int(m["h"]*0.85))
        x = f"{m['x']+m['w']/2}-text_w/2" if m.get("center") else f"{m['x']}"
        parts.append(f"drawtext=fontfile='{font}':textfile='{textfile(m['text'])}':fontcolor={m.get('color','0xECECEF')}:fontsize={size}:x={x}:y={m['y']}+({m['h']}-text_h)/2:enable='{en}'")
    return parts

def shift(off):
    """Moves a stream so that its clock becomes the real timeline (real = video time + off)."""
    return f"tpad=start_duration={off}:start_mode=clone" if off > 0 else f"trim=start={-off},setpts=PTS-STARTPTS"

def finish(spec, mp4):
    if spec.get("gif"):
        pal = tmp / "pal.png"; fps = spec.get("gif_fps", 12); gw = spec.get("gif_width", 960)
        vf = f"fps={fps},scale={gw}:-1:flags=lanczos"
        run(["ffmpeg","-y","-i",mp4,"-vf",vf+f",palettegen=stats_mode=diff:max_colors={spec.get('gif_colors',128)}",str(pal)])
        run(["ffmpeg","-y","-i",mp4,"-i",str(pal),"-filter_complex",vf+f"[x];[x][1:v]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle","-loop","0",spec["gif"]])
        print("gif", spec["gif"], round(os.path.getsize(spec["gif"])/1e6,2), "MB")
    print("mp4", mp4, round(os.path.getsize(mp4)/1e6,2), "MB")

def trim_args(spec):
    t = spec.get("trim"); a = []
    if t: a += ["-ss", str(t[0])]
    return a

def enc(): return ["-c:v","libx264","-preset","medium","-crf","22","-pix_fmt","yuv420p","-r","30","-movflags","+faststart","-an"]

def compose_pc_phone(spec):
    pc, phone = spec["pc"], spec["phone"]
    pw, ph, pd = probe(pc); fw, fh, fd = probe(phone)
    marks = json.load(open(spec["marks"])); pcm = json.load(open(spec["pc_masks"])) if spec.get("pc_masks") else []
    phm = json.load(open(spec["phone_masks"])) if spec.get("phone_masks") else []
    po, fo = spec.get("pc_off", 0), spec.get("phone_off", 0)
    marks = [{"t": round(m["t"] - 0.5 + spec.get("caption_lead", 0.1), 2), "text": m["text"]} for m in marks]
    end = spec["trim"][1] if spec.get("trim") else min(pd + po, 999)
    ph_h = 570; ph_w = int(ph_h * fw / fh) // 2 * 2
    crop = spec.get("pc_crop") or [0, 0, pw, ph]
    avail = W - 3*40 - ph_w - 12; s = min(avail / crop[2], 590 / crop[3])
    pc_w = int(crop[2] * s) // 2 * 2; pc_h = int(crop[3] * s) // 2 * 2
    pc_x = 40 + (avail - pc_w)//2; pc_y = 110 + (590 - pc_h)//2; ph_x, ph_y = W - 40 - ph_w - 6, 110 + (590 - ph_h)//2
    hold = "tpad=stop_mode=clone:stop_duration=120"
    f = [f"color=c={BG}:s={W}x{H}:r=30[bg]"]
    f.append("[0:v]fps=30," + ",".join(mask_filters(pcm, pc) + [f"crop={crop[2]}:{crop[3]}:{crop[0]}:{crop[1]}", shift(po), hold, f"scale={pc_w}:{pc_h}:flags=lanczos", f"pad=w=iw+6:h=ih+6:x=3:y=3:color={BORDER}"]) + "[pcv]")
    f.append("[1:v]fps=30," + ",".join(mask_filters(phm, phone) + [shift(fo), hold, f"scale={ph_w}:{ph_h}:flags=lanczos", f"pad=w=iw+6:h=ih+6:x=3:y=3:color={BORDER}"]) + "[phv]")
    f.append(f"[bg][pcv]overlay={pc_x}:{pc_y}:shortest=1[a]; [a][phv]overlay={ph_x}:{ph_y}:shortest=1[b]")
    f.append("[b]" + ",".join(captions(marks, end)) + "[out]")
    mp4 = spec["out"]
    run(["ffmpeg","-y","-i",pc,"-i",phone,"-filter_complex",";".join(f),"-map","[out]","-t",str(end - (spec["trim"][0] if spec.get("trim") else 0))] + trim_args(spec) + enc() + [mp4])
    finish(spec, mp4)

def compose_tablet_pc(spec):
    tab, pc = spec["tablet"], spec["pc"]
    tw, th, td = probe(tab); pw, ph, pd = probe(pc)
    marks = json.load(open(spec["marks"])); masks = json.load(open(spec["masks"])) if spec.get("masks") else []
    end = min(td, pd)
    tab_w = 820; tab_h = int(tab_w * th / tw) // 2 * 2
    crop = spec["pc_crop"]   # x,y,w,h of the PC capture shown as an inset
    in_w = W - 40 - 40 - tab_w - 30 - 6; in_h = int(in_w * crop[3] / crop[2]) // 2 * 2
    f = [f"color=c={BG}:s={W}x{H}:r=30[bg]"]
    f.append(f"[0:v]fps=30,scale={tab_w}:{tab_h}:flags=lanczos,pad=w=iw+6:h=ih+6:x=3:y=3:color={BORDER}[tv]")
    f.append("[1:v]fps=30," + ",".join(mask_filters(masks, pc) + [f"crop={crop[2]}:{crop[3]}:{crop[0]}:{crop[1]}", f"scale={in_w}:{in_h}:flags=lanczos", f"pad=w=iw+6:h=ih+6:x=3:y=3:color={BORDER}"]) + "[pv]")
    ty = 110 + (590 - tab_h)//2
    f.append(f"[bg][tv]overlay=40:{ty}:shortest=1[a]; [a][pv]overlay={W-40-in_w-6}:{ty}:shortest=1[b]")
    lab = f"drawtext=fontfile='{FONT}':textfile='{textfile('On the PC')}':fontcolor=0x9A9AA3:fontsize=22:x={W-40-in_w-6}:y={ty+in_h+16}"
    f.append("[b]" + ",".join(captions(marks, end) + [lab]) + "[out]")
    mp4 = spec["out"]
    run(["ffmpeg","-y","-i",tab,"-i",pc,"-filter_complex",";".join(f),"-map","[out]","-t",str(end)] + trim_args(spec) + enc() + [mp4])
    finish(spec, mp4)

def compose_terminal(spec):
    src = spec["term"]; sw, sh, sd = probe(src)
    segs = spec.get("segments") or [{"from":0,"to":sd,"speed":1}]
    marks = json.load(open(spec["marks"]))
    parts, labels = [], []
    for i, s in enumerate(segs):
        sp = s.get("speed", 1)
        parts.append(f"[0:v]trim=start={s['from']}:end={s['to']},setpts=(PTS-STARTPTS)/{sp},fps=25[s{i}]"); labels.append(f"[s{i}]")
    parts.append("".join(labels) + f"concat=n={len(segs)}:v=1:a=0[v]")
    top = 76; out_w, out_h = sw, sh + top
    parts.append(f"[v]pad=w={out_w}:h={out_h}:x=0:y={top}:color={BG}[p]")
    end = sum((s['to']-s['from'])/s.get('speed',1) for s in segs)
    parts.append("[p]" + ",".join(captions(marks, end, size=32, y=20)) + "[out]")
    mp4 = spec["out"]
    run(["ffmpeg","-y","-i",src,"-filter_complex",";".join(parts),"-map","[out]"] + trim_args(spec) + enc() + [mp4])
    finish(spec, mp4)

if __name__ == "__main__":
    spec = json.load(open(sys.argv[1]))
    {"pc+phone": compose_pc_phone, "tablet+pc": compose_tablet_pc, "terminal": compose_terminal}[spec["layout"]](spec)
