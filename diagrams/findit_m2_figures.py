"""FindIt M2 - Figure 2.1 (layers and modules) and Figure 3.1 (deployment view). Person 1.

Run:  python findit_m2_figures.py
Needs: matplotlib.  Output: findit_layers.png and findit_deployment.png in this folder.
"""
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch, Rectangle
from matplotlib.lines import Line2D

FONT = "DejaVu Sans"


def box(ax, x, y, w, h, fill, edge, text="", color="black", size=8, bold=False, dashed=False, radius=0.02, lw=1.0):
    ax.add_patch(FancyBboxPatch((x, y), w, h, boxstyle=f"round,pad=0,rounding_size={radius}",
                                facecolor=fill, edgecolor=edge, linewidth=lw,
                                linestyle="--" if dashed else "-"))
    if text:
        ax.text(x + w / 2, y + h / 2, text, ha="center", va="center", fontsize=size, color=color,
                fontweight="bold" if bold else "normal", family=FONT, wrap=True)


# ---------------------------------------------------------------------------
# Figure 2.1 - four layers (columns) and six modules (rows)
# ---------------------------------------------------------------------------
def layers_figure(path="findit_layers.png"):
    columns = [
        ("Module", "#1F4E79", "#E3ECF7"),
        ("1 Presentation", "#2E75B6", "#DCE9F7"),
        ("2 Business", "#3A7D22", "#E2EFDA"),
        ("3 Persistence", "#C55A11", "#FBE5D6"),
        ("4 Database", "#6E4AAB", "#E8E0F5"),
    ]
    rows = [
        ("Reports", "Report controller and views", "Report service", "Report entities (EF Core)", "Report data"),
        ("Search", "Search controller and views", "Search service (public fields\nonly)", "Indexes on public columns", "Reads public data only"),
        ("Claims", "Claim and review pages", "Claim service (workflow,\ntransaction)", "Claim entities, transaction\n(SaveChanges)", "Claims, item status"),
        ("Notifications", "No pages", "Outbox processor (worker),\nnotification interface", "Outbox entities", "Outbox events"),
        ("Identity and\nAuthorization", "Login and register pages,\nrole policies", "Role and ownership rules,\nsecurity log", "User and role entities", "Users, roles, security log"),
        ("Categories\n(Administration)", "Category admin pages", "Category service", "Category entities", "Categories"),
    ]

    fig, ax = plt.subplots(figsize=(10, 6.2))
    ax.set_xlim(0, 10)
    ax.set_ylim(0, 6.6)
    ax.axis("off")
    ax.text(5, 6.45, "FindIt - Layers and Modules", ha="center", fontsize=11, fontweight="bold", family=FONT)
    ax.annotate("", xy=(9.7, 6.1), xytext=(1.8, 6.1), arrowprops=dict(arrowstyle="->", color="#444444"))
    ax.text(5.6, 6.1, " each layer may call only the layer to its right (closed layers) ", ha="center", va="center",
            fontsize=7.5, style="italic", color="#444444", backgroundcolor="white", family=FONT)

    cw, ch, gap = 1.9, 0.72, 0.06
    x0, ytop = 0.1, 5.55
    for c, (title, dark, _) in enumerate(columns):
        box(ax, x0 + c * (cw + gap), ytop, cw, 0.38, dark, dark, title, "white", 8.5, True)
    for r, row in enumerate(rows):
        y = ytop - (r + 1) * (ch + gap)
        for c, cell in enumerate(row):
            _, dark, light = columns[c]
            italic = cell == "No pages"
            box(ax, x0 + c * (cw + gap), y, cw, ch, light, dark, "", size=7.5)
            ax.text(x0 + c * (cw + gap) + cw / 2, y + ch / 2, cell, ha="center", va="center", family=FONT,
                    fontsize=8 if c == 0 else 7.2, fontweight="bold" if c == 0 else "normal",
                    color="#1F4E79" if c == 0 else ("#777777" if italic else "black"), style="italic" if italic else "normal")

    fig.savefig(path, dpi=220, bbox_inches="tight")
    plt.close(fig)


# ---------------------------------------------------------------------------
# Figure 3.1 - deployment view (three tiers + external email service)
# ---------------------------------------------------------------------------
def deployment_figure(path="findit_deployment.png"):
    navy, grey, node_fill, node_edge = "#1F4E79", "#666666", "#F2F5FA", "#5B9BD5"

    fig, ax = plt.subplots(figsize=(10, 4.8))
    ax.set_xlim(0, 10)
    ax.set_ylim(0, 4.8)
    ax.axis("off")
    ax.text(5, 4.65, "FindIt - Deployment View", ha="center", fontsize=11, fontweight="bold", family=FONT)

    # Nodes (machines)
    box(ax, 0.1, 1.2, 2.0, 3.2, node_fill, node_edge, dashed=True)
    ax.text(0.2, 4.25, "User device", fontsize=8, fontweight="bold", color=navy, family=FONT)
    ax.text(0.2, 4.08, "laptop or phone", fontsize=6.5, family=FONT)

    box(ax, 3.3, 0.85, 3.5, 3.55, node_fill, node_edge, dashed=True)
    ax.text(3.4, 4.25, "Web server", fontsize=8, fontweight="bold", color=navy, family=FONT)
    ax.text(3.4, 4.08, "free-tier hosting or lab server (T7)", fontsize=6.5, family=FONT)

    box(ax, 7.6, 2.75, 2.3, 1.65, node_fill, node_edge, dashed=True)
    ax.text(7.7, 4.25, "Database server", fontsize=8, fontweight="bold", color=navy, family=FONT)

    # Software
    box(ax, 0.35, 2.65, 1.5, 0.95, navy, navy, "Web browser\n[HTML, CSS, JS]", "white", 7.5)
    box(ax, 3.5, 2.55, 3.1, 1.35, navy, navy,
        "FindIt Web Application\n[ASP.NET Core MVC]\nPresentation, Business and\nPersistence layers", "white", 7.5)
    box(ax, 3.5, 1.65, 3.1, 0.75, navy, navy,
        "Notification worker\n[background service]\nevent handler, sends queued emails", "white", 7.2)
    box(ax, 3.5, 0.95, 3.1, 0.55, navy, navy, "Photo folder\n[files on disk] item photos (T5)", "white", 7.2)
    box(ax, 7.8, 3.0, 1.9, 0.95, navy, navy, "SQL Server\n[FindIt database]", "white", 7.5)
    box(ax, 7.6, 1.0, 2.3, 0.95, grey, grey, "Email service\n[External system]\nsends emails", "white", 7.5)

    # Communication
    ax.annotate("", xy=(3.5, 3.12), xytext=(1.85, 3.12), arrowprops=dict(arrowstyle="->", lw=1.1))
    ax.text(2.6, 3.2, "HTTPS", fontsize=6.5, family=FONT)
    ax.annotate("", xy=(7.8, 3.5), xytext=(6.6, 3.5), arrowprops=dict(arrowstyle="->", lw=1.1))
    ax.text(6.65, 3.6, "SQL, encrypted", fontsize=6.5, family=FONT)
    ax.annotate("", xy=(8.2, 3.0), xytext=(6.6, 2.05), arrowprops=dict(arrowstyle="->", lw=1.1, linestyle="--"))
    ax.text(6.7, 2.62, "reads outbox", fontsize=6.5, family=FONT)
    ax.annotate("", xy=(7.6, 1.55), xytext=(6.6, 1.9), arrowprops=dict(arrowstyle="->", lw=1.6))
    ax.text(6.75, 1.5, "SMTP / API", fontsize=6.5, family=FONT)

    # Legend
    ly = 0.35
    ax.add_patch(Rectangle((0.1, ly), 0.3, 0.15, color=navy)); ax.text(0.45, ly + 0.07, "FindIt software", fontsize=6.5, va="center", family=FONT)
    ax.add_patch(Rectangle((1.6, ly), 0.3, 0.15, color=grey)); ax.text(1.95, ly + 0.07, "External system", fontsize=6.5, va="center", family=FONT)
    ax.add_patch(Rectangle((3.2, ly), 0.3, 0.15, facecolor=node_fill, edgecolor=node_edge, linestyle="--"))
    ax.text(3.55, ly + 0.07, "Node (machine)", fontsize=6.5, va="center", family=FONT)
    ax.add_line(Line2D([4.8, 5.2], [ly + 0.07, ly + 0.07], color="black")); ax.text(5.25, ly + 0.07, "Communication", fontsize=6.5, va="center", family=FONT)
    ax.add_line(Line2D([6.4, 6.8], [ly + 0.07, ly + 0.07], color="black", linestyle="--")); ax.text(6.85, ly + 0.07, "Internal data read", fontsize=6.5, va="center", family=FONT)

    fig.savefig(path, dpi=220, bbox_inches="tight")
    plt.close(fig)


if __name__ == "__main__":
    layers_figure()
    deployment_figure()
    print("Wrote findit_layers.png and findit_deployment.png")
