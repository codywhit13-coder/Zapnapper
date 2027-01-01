#!/bin/bash
# Plays the whole leaderboard flow against a server on this PC (Server/test/pc-server.mjs), in three screen shapes at once,
# once without a server, and once with a bad connection, two people on one phone and a change of week. Needs a PC build, Node and Git Bash; takes about half a minute.
# Pictures and reports go to Tests/build/ranks. The server is empty at every start and its other players are simulated.
cd "$(dirname "$0")/.." || exit 1
here=$(pwd -W); out=Tests/build/ranks
shapes=("iphone-17 402 874 62 34 8798" "iphone-se 375 667 20 0 8798" "ipad-wide 1100 800 20 0 8798" "no-server 402 874 62 34 9" "trouble 402 874 62 34 8799")
for s in "${shapes[@]}"; do set -- $s; mkdir -p $out/$1; rm -f $out/$1/*.ppm $out/$1/*.txt $out/$1/*.log; done
cd Server || exit 1; node test/pc-server.mjs 8798 --players > ../$out/server.log 2>&1 & server=$!
node test/pc-server.mjs 8799 > ../$out/server2.log 2>&1 & server2=$!
cd "$here" || exit 1
for i in $(seq 60); do grep -q ready $out/server.log && break; sleep 0.5; done
games=()
for s in "${shapes[@]}"; do set -- $s
  timeout 100 Game/Builds/Windows/Game.exe -popupwindow -screen-fullscreen 0 -screen-width $2 -screen-height $3 -notch-top $4 -notch-bottom $5 -check "$here/$out/$1" -ranks $([ $1 = trouble ] && echo -trouble) -server http://127.0.0.1:$6 -logFile $out/$1/game.log > /dev/null & games+=($!)
done
wait "${games[@]}"; kill $server $server2
bad=0
for s in "${shapes[@]}"; do set -- $s; echo "== $1"
  cat $out/$1/ranks.txt || bad=1
  grep -q "^ranks" $out/$1/ranks.txt && ! grep -q PROBLEM $out/$1/ranks.txt || bad=1
  grep -hE "Exception" $out/$1/game.log | sort -u | head -5
done
[ $bad = 0 ] && echo "RANKS OK" || { echo "RANKS HAVE PROBLEMS"; exit 1; }
