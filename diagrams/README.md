# FindIt diagrams – source files

Every diagram in the milestone documents is drawn from a source file in this folder.
Run `render.sh` (or the single command listed next to each file) to draw it again.

| Figure | Document | Source | Tool |
|---|---|---|---|
| System context (C4 Level 1), Figure 1 | M1, Section 3 | `findit_context.puml`, `diagram.py` | PlantUML (C4-PlantUML) / Python + matplotlib |
| Layers and modules, Figure 2.1 | M2, Section 2.5 | `findit_m2_figures.py` → `findit_layers.png` | Python + matplotlib |
| Container view (C4 Level 2), Figure 1 | M2, Section 3 | `findit_container.dot` | Graphviz |
| Component view (C4 Level 3), Figure 2 | M2, Section 3 | `findit_component.dot` | Graphviz |
| Deployment view, Figure 3.1 | M2, Section 3 | `findit_m2_figures.py` → `findit_deployment.png` | Python + matplotlib |
| Sequence 1 – claim approved (QAS4), Figure 3.2 | M2, Section 3 | `findit_seq_claim_approved.mmd`, `cfg_seq1.json` | Mermaid CLI |
| Sequence 2 – email service down (QAS5), Figure 3.3 | M2, Section 3 | `findit_seq_email_down.mmd`, `cfg_seq2.json` | Mermaid CLI |
| Data view, Figure 3.4 | M2, Section 3 | `findit_data.dot` | Graphviz |

Note: the data view and the two sequence diagrams are the original source files (Person 3).
The context, container, component, layers and deployment sources were lost after M2 and were
re-created on December 11, 2026 from the published figures; they draw the same elements,
relationships and legends.
