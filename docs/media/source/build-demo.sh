#!/usr/bin/env bash
# Builds the demo video and the GIFs from a recorded take. Run from the folder that holds take1/ (pc.mp4, phone.mp4, marks.json).
# Needs ffmpeg, Python with Pillow. Offsets line the two recordings up: real time = video time + offset.
set -euo pipefail
python compose.py specs/demo.json            # side-by-side demo with captions -> demo-main.mp4
python compose.py specs/pair.json            # setup GIF: pairing
python compose.py specs/edit.json            # usage GIF: adding a button
F='C\:/Windows/Fonts/seguisb.ttf'; R='C\:/Windows/Fonts/segoeui.ttf'
card() { # file seconds title line2 line3
  ffmpeg -y -v error -f lavfi -i "color=c=0x0C0C0E:s=1280x720:r=30:d=$2" -vf "drawtext=fontfile='$F':text='$3':fontcolor=0xA98BFF:fontsize=84:x=(w-text_w)/2:y=250,drawtext=fontfile='$R':text='$4':fontcolor=0xECECEF:fontsize=38:x=(w-text_w)/2:y=370,drawtext=fontfile='$R':text='$5':fontcolor=0x8A8A92:fontsize=28:x=(w-text_w)/2:y=440,fade=t=in:st=0:d=0.5,fade=t=out:st=$(python -c "print($2-0.5)"):d=0.5" -c:v libx264 -pix_fmt yuv420p -crf 20 -an "$1"
}
card intro.mp4 3 'HomeDeck' 'Turn your phone into a button deck for your PC' 'Pair it, tap a button, build your own - in about a minute'
card outro.mp4 3.5 'Try it yourself' 'github.com/miladild/HomeDeck' 'Setup guide\: docs/setup.md'
ffmpeg -y -v error -i intro.mp4 -i demo-main.mp4 -i outro.mp4 -filter_complex "[0:v][1:v][2:v]concat=n=3:v=1:a=0[v]" -map "[v]" -c:v libx264 -preset medium -crf 22 -pix_fmt yuv420p -movflags +faststart -an demo.mp4
