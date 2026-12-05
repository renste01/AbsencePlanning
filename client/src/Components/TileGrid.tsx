import type { ReactNode } from "react";
import { Link } from "react-router";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import "../index.css";

export type Tile = {
    to: string;
    title: string;
    sub: string;
    icon: ReactNode;
    accent?: boolean;
};

export function TileGrid({ tiles }: { tiles: Tile[] }) {
    const c = COLOURS;
    const style = { background: c.surface, borderColor: c.border, color: c.text };

    return (
        <main className="mp__grid">
            {tiles.map((tile) => (
                <Link key={tile.to} to={tile.to} className="mp__tile" style={style}>
                    <span style={{ color: tile.accent ? c.accent : c.primary }}>{tile.icon}</span>
                    <span className="mp__tile-title">{tile.title}</span>
                    <span className="mp__tile-sub" style={{ color: c.muted }}>{tile.sub}</span>
                </Link>
            ))}
        </main>
    );
}

export default TileGrid;