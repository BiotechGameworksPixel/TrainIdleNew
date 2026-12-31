"""Puts the playtest incomes (playtests.json) and the material costs into template.html and writes index.html."""
import json, sys, os, base64
sys.dont_write_bytecode = True
here = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, here)
import materials
D = dict(play=json.load(open(f'{here}/playtests.json')), mats=materials.totals())
art = 'Assets/_Project/Art/Sprites/Trains/Spr_Loco_RedTankEngine.png'
h = open(f'{here}/template.html', encoding='utf-8').read().replace('/*DATA*/', json.dumps(D)).replace('/*TRAIN*/', 'data:image/png;base64,' + base64.b64encode(open(art, 'rb').read()).decode())
open(f'{here}/index.html', 'w', encoding='utf-8', newline='\n').write(h)
