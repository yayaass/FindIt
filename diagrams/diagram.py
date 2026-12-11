"""FindIt M1 - System context diagram (C4 Level 1), drawn with matplotlib. Person 2.

Same content as findit_context.puml, for machines without PlantUML.
Run:  python diagram.py      Output: findit_context.png
"""
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch, Circle, Rectangle

FONT = "DejaVu Sans"
PERSON, SYSTEM, EXTERNAL = "#08427B", "#1F4E79", "#666666"


def box(ax, x, y, w, h, fill, title, kind, text, big=False):
    ax.add_patch(FancyBboxPatch((x, y), w, h, boxstyle="round,pad=0,rounding_size=0.08",
                                facecolor=fill, edgecolor="black", linewidth=1.2))
    ax.text(x + w / 2, y + h * (0.70 if big else 0.68), title, ha="center", va="center", color="white",
            fontsize=13 if big else 8, fontweight="bold", family=FONT)
    ax.text(x + w / 2, y + h * (0.40 if big else 0.36), f"[{kind}]\n{text}", ha="center", va="center",
            color="white", fontsize=6.5, family=FONT)


def person(ax, x, y, title, text):
    ax.add_patch(Circle((x + 0.7, y + 0.9), 0.13, color=PERSON, ec="black"))
    box(ax, x, y, 1.4, 0.78, PERSON, title, "Person", text)


def arrow(ax, start, end, label, offset=(0, 0.08)):
    ax.annotate("", xy=end, xytext=start, arrowprops=dict(arrowstyle="-|>", lw=1, color="black"))
    mx, my = (start[0] + end[0]) / 2 + offset[0], (start[1] + end[1]) / 2 + offset[1]
    ax.text(mx, my, label, ha="center", va="center", fontsize=6, family=FONT, backgroundcolor="white")


def main(path="findit_context.png"):
    fig, ax = plt.subplots(figsize=(7, 5.2))
    ax.set_xlim(0, 7)
    ax.set_ylim(0, 5.2)
    ax.axis("off")
    ax.text(3.5, 5.05, "FindIt - System Context Diagram (C4 Level 1)", ha="center", fontsize=11, fontweight="bold", family=FONT)

    person(ax, 0.2, 3.5, "Student", "Reports, searches,\nclaims items")
    person(ax, 0.2, 2.1, "Security Staff", "Reviews claims,\nhands over items")
    person(ax, 0.2, 0.7, "Administrator", "Manages users,\nroles, and categories")
    box(ax, 4.3, 1.5, 1.8, 1.65, SYSTEM, "FindIt", "Software System",
        "University lost-and-found\nsystem: reports, search,\nclaims, security review,\nitem return", big=True)
    box(ax, 4.3, 3.9, 1.8, 0.65, EXTERNAL, "Email Service", "External System", "Sends notification emails")

    arrow(ax, (1.6, 3.7), (4.3, 2.9), "Reports items, searches,\nsubmits claims")
    arrow(ax, (1.6, 2.45), (4.3, 2.45), "Reviews claims, records private\ndetails, marks items Returned")
    arrow(ax, (1.6, 1.1), (4.3, 1.9), "Manages users, roles,\nand categories")
    arrow(ax, (5.2, 3.15), (5.2, 3.9), "Sends claim-decision\nemails", offset=(0.45, 0))
    arrow(ax, (4.3, 4.25), (1.6, 4.05), "Delivers notification\nemails to the claimant", offset=(0, 0.18))

    ly = 0.2
    ax.add_patch(Rectangle((1.4, ly), 0.3, 0.12, color=PERSON)); ax.text(1.75, ly + 0.06, "Person (user)", fontsize=6.5, va="center", family=FONT)
    ax.add_patch(Rectangle((3.0, ly), 0.3, 0.12, color=SYSTEM)); ax.text(3.35, ly + 0.06, "FindIt (system)", fontsize=6.5, va="center", family=FONT)
    ax.add_patch(Rectangle((4.6, ly), 0.3, 0.12, color=EXTERNAL)); ax.text(4.95, ly + 0.06, "External system", fontsize=6.5, va="center", family=FONT)
    ax.text(0.85, ly + 0.06, "Legend", fontsize=7, fontweight="bold", va="center", family=FONT)

    fig.savefig(path, dpi=220, bbox_inches="tight")
    plt.close(fig)
    print(f"Wrote {path}")


if __name__ == "__main__":
    main()
