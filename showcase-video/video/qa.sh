#!/bin/sh
# Frames every 2 s + loudness of a render, using only Remotion's bundled (filterless) ffmpeg.
# Usage: sh qa.sh out/file.mp4 out/qa/dir
mkdir -p "$2"
i=0
while [ $i -le 82 ]; do
  npx remotion ffmpeg -y -loglevel error -ss $i -i "$1" -frames:v 1 -q:v 4 "$2/t$(printf %02d $i).jpg" 2>/dev/null
  i=$((i+2))
done
npx remotion ffmpeg -y -loglevel error -i "$1" -vn -ac 1 -ar 16000 -f wav "$2/audio.wav"
node -e '
const b=require("fs").readFileSync(process.argv[1]);let o=44,peak=0,sum=0,n=0,blocks=[];let bp=0,bs=0,bn=0;
for(;o+1<b.length;o+=2){const v=Math.abs(b.readInt16LE(o))/32768;peak=Math.max(peak,v);sum+=v*v;n++;bp=Math.max(bp,v);bs+=v*v;bn++;if(bn===16000){blocks.push(bp);bp=0;bs=0;bn=0;}}
const db=x=>(20*Math.log10(x||1e-9)).toFixed(1);
console.log("peak dBFS",db(peak),"rms dBFS",db(Math.sqrt(sum/n)));console.log("per-second peak dB:",blocks.map(db).join(" "));' "$2/audio.wav"
