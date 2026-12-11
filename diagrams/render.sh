#!/bin/sh
# Re-draw every FindIt diagram from its source.
# Needs: Graphviz "dot", mermaid-cli "mmdc", Python 3 with matplotlib (PlantUML optional).
cd "$(dirname "$0")"

# M1 - context view
python diagram.py                                   # -> findit_context.png
# plantuml findit_context.puml                      # same diagram with C4-PlantUML

# M2 - container, component and data views (Graphviz)
dot -Tpng -Gdpi=220 findit_container.dot -o findit_container.png
dot -Tpng -Gdpi=220 findit_component.dot -o findit_component.png
dot -Tpng -Gdpi=220 findit_data.dot      -o findit_data.png
dot -Tsvg           findit_data.dot      -o findit_data.svg

# M2 - layers (Figure 2.1) and deployment (Figure 3.1)
python findit_m2_figures.py                         # -> findit_layers.png, findit_deployment.png

# M2 - sequence diagrams (Mermaid)
mmdc -c cfg_seq1.json -i findit_seq_claim_approved.mmd -o findit_seq_claim_approved.png -s 3 -b white
mmdc -c cfg_seq2.json -i findit_seq_email_down.mmd     -o findit_seq_email_down.png     -s 3 -b white
