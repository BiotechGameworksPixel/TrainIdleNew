"""Puts data.json (from export.py) into template.html and writes index.html, the graph page."""
import os
h = os.path.dirname(os.path.abspath(__file__))
open(f"{h}/index.html", "w", encoding="utf-8", newline="\n").write(open(f"{h}/template.html", encoding="utf-8").read().replace("/*DATA*/", open(f"{h}/data.json").read()))
