import csv
import os
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np


def load_series(csv_path):
    series = {}
    with open(csv_path, "r", encoding="utf-8") as f:
        reader = csv.DictReader(f)
        for row in reader:
            run_id = row["run_id"]
            if run_id not in series:
                series[run_id] = ([], [])
            series[run_id][0].append(float(row["step"]) / 1e6)
            series[run_id][1].append(float(row["mean_reward"]))
    return series


def setup_style():
    plt.rcParams.update({
        "font.size": 14.4,
        "axes.titlesize": 14.4,
        "axes.labelsize": 14.4,
        "xtick.labelsize": 13.5,
        "ytick.labelsize": 14.0,
        "legend.fontsize": 13.5,
        "font.family": "DejaVu Sans",
        "axes.facecolor": "white",
        "figure.facecolor": "white",
        "savefig.facecolor": "white",
    })


def save_both(fig, out_dirs, stem):
    for out_dir in out_dirs:
        if os.path.isdir(os.path.dirname(out_dir)) or os.path.isdir(out_dir):
            os.makedirs(out_dir, exist_ok=True)
            pdf_path = os.path.join(out_dir, f"{stem}.pdf")
            png_path = os.path.join(out_dir, f"{stem}.png")
            fig.savefig(pdf_path, bbox_inches="tight")
            fig.savefig(png_path, dpi=300, bbox_inches="tight")
            print("Saved:", pdf_path)


def plot_learning_curves(base_dir, out_dirs):
    csv_v2 = os.path.join(base_dir, "ml-agents", "results", "all_training_rewards_v2.csv")
    csv_curr = os.path.join(base_dir, "ml-agents", "results", "all_training_rewards_curriculum.csv")
    series_v2 = load_series(csv_v2)
    series_curr = load_series(csv_curr) if os.path.exists(csv_curr) else {}

    fig, axes = plt.subplots(2, 1, figsize=(6.35, 8.1), sharex=True, sharey=True)

    static_specs = [
        (series_v2, "PPO_Disc_Static", "PPO Discrete (Static)", "#1d4ed8", "-", 2.4),
        (series_v2, "PPO_Cont_Static", "PPO Continuous (Static)", "#16a34a", "--", 2.4),
        (series_v2, "SAC_Cont_Static", "SAC Continuous (Static)", "#dc2626", "-.", 2.2),
    ]
    dynamic_specs = [
        (series_v2, "PPO_Disc_Dynamic", "PPO Discrete (Dynamic)", "#1d4ed8", "-", 2.4),
        (series_curr, "PPO_Cont_Dynamic_Curr", "PPO Cont (Dyn, Curr.)", "#7c3aed", "-", 2.4),
        (series_v2, "PPO_Cont_Dynamic", "PPO Cont (Dyn, с нуля)", "#ea580c", "--", 2.2),
        (series_v2, "SAC_Cont_Dynamic", "SAC Continuous (Dyn)", "#dc2626", "-.", 2.0),
    ]

    panels = [
        (axes[0], "Статическая среда (StaticObstacles)", static_specs),
        (axes[1], "Динамическая среда (DynamicObstacles)", dynamic_specs),
    ]

    for ax, title, specs in panels:
        ax.axhline(0.0, color="#94a3b8", linewidth=1.0, linestyle=":")
        for src, run_id, label, color, ls, lw in specs:
            if run_id in src:
                x, y = src[run_id]
                ax.plot(x, y, label=label, color=color, linestyle=ls, linewidth=lw)
        ax.set_title(title, pad=8)
        ax.set_ylabel("Средняя награда")
        ax.set_ylim(-0.30, 1.22)
        ax.set_xlim(0.0, 1.22)
        ax.grid(True, color="#cbd5e1", linestyle="-", linewidth=0.7, alpha=0.8)
        ax.legend(loc="center right", frameon=True, facecolor="white", edgecolor="#cbd5e1")

    axes[1].set_xlabel("Число шагов обучения, млн")
    plt.tight_layout()
    save_both(fig, out_dirs, "v2_learning_curves")
    plt.close(fig)


def plot_benchmark_comparison(out_dirs):
    fig, axes = plt.subplots(2, 1, figsize=(6.45, 8.6))

    labels_top = ["PPO-Disc\n(Static)", "PPO-Cont\n(Static)", "PPO-Cont\n(Dyn)", "PPO-Disc\n(Dyn)", "SAC\n(St/Dyn)"]
    v1_vals = [99.0, 97.3, 44.0, 0.0, 0.0]
    v2_vals = [100.0, 100.0, 100.0, 99.0, 0.0]

    x = np.arange(len(labels_top))
    width = 0.38

    ax0 = axes[0]
    bars1 = ax0.bar(x - width / 2, v1_vals, width, label="Базовая серия v1", color="#94a3b8", edgecolor="#475569")
    bars2 = ax0.bar(x + width / 2, v2_vals, width, label="Финальная серия v2", color="#1d4ed8", edgecolor="#1e3a8a")

    ax0.set_title("Доля успешных эпизодов (100 эп.)", pad=40)
    ax0.set_ylabel("Успех, %")
    ax0.set_ylim(0, 122)
    ax0.set_xticks(x)
    ax0.set_xticklabels(labels_top, fontsize=13.0)
    ax0.grid(True, axis="y", color="#cbd5e1", linewidth=0.7, alpha=0.8)
    ax0.legend(loc="lower center", bbox_to_anchor=(0.5, 1.01), ncol=2, frameon=True, facecolor="white", edgecolor="#cbd5e1", fontsize=13.5)

    for i, b in enumerate(bars1):
        val = b.get_height()
        txt = "н/и" if i == 3 else f"{val:.0f}%"
        ax0.text(b.get_x() + b.get_width() / 2 - 0.05, val + 2.5, txt, ha="center", va="bottom", fontsize=11.2)
    for b in bars2:
        val = b.get_height()
        ax0.text(b.get_x() + b.get_width() / 2 + 0.06, val + 2.5, f"{val:.0f}%", ha="center", va="bottom", fontsize=11.2, fontweight="bold")

    labels_bot = ["PPO-Disc\n(Static)", "PPO-Cont\n(Static)", "PPO-Disc\n(Dyn)", "PPO-Cont\n(Curr.)"]
    succ_v2 = [100.0, 100.0, 99.0, 100.0]
    eff_v2 = [95.2, 87.8, 92.0, 80.8]

    x2 = np.arange(len(labels_bot))
    ax1 = axes[1]
    b_s = ax1.bar(x2 - width / 2, succ_v2, width, label="Успех, %", color="#16a34a", edgecolor="#14532d")
    b_e = ax1.bar(x2 + width / 2, eff_v2, width, label="Эффективность, %", color="#2563eb", edgecolor="#1e3a8a")

    ax1.set_title("Качество навигации моделей PPO (v2)", pad=40)
    ax1.set_ylabel("Показатель, %")
    ax1.set_ylim(0, 122)
    ax1.set_xticks(x2)
    ax1.set_xticklabels(labels_bot, fontsize=13.5)
    ax1.grid(True, axis="y", color="#cbd5e1", linewidth=0.7, alpha=0.8)
    ax1.legend(loc="lower center", bbox_to_anchor=(0.5, 1.01), ncol=2, frameon=True, facecolor="white", edgecolor="#cbd5e1", fontsize=13.5)

    for b in b_s:
        val = b.get_height()
        ax1.text(b.get_x() + b.get_width() / 2 - 0.02, val + 2.5, f"{val:.0f}%", ha="center", va="bottom", fontsize=12.5)
    for b in b_e:
        val = b.get_height()
        ax1.text(b.get_x() + b.get_width() / 2 + 0.02, val + 2.5, f"{val:.1f}%", ha="center", va="bottom", fontsize=12.5)

    plt.tight_layout(h_pad=2.2)
    save_both(fig, out_dirs, "v2_benchmark_comparison")
    plt.close(fig)


def main():
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out_dirs = [
        os.path.join(base_dir, "report", "fig"),
        r"C:\University\NIR\5_Sem\report_overleaf\fig",
    ]
    setup_style()
    plot_learning_curves(base_dir, out_dirs)
    plot_benchmark_comparison(out_dirs)


if __name__ == "__main__":
    main()
