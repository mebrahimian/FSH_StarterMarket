import { useId, useMemo, useState } from "react";

export interface PortfolioNetworkHolding {
    holdingAssetId: number;
    listedCompanyId: number | null;
    unlistedCompanyId: number | null;
    symbol: string | null;
    companyName: string;

    industryId: string | null;
    industryName: string | null;
    industryGroupId: string | null;
    industryGroupName: string | null;

    quantity: number;
    ownershipPercent: number | null;

    price: number | null;
    priceTradeDate: string | null;

    marketValue: number | null;
    weightPercent: number | null;

    monthlyChangePercent: number | null;
    annualChangePercent: number | null;

    movementType: number;
}

export interface PortfolioNetworkData {
    companyId: number;
    symbol: string | null;
    companyName: string;
    periodEndDate: string;
    totalMarketValue: number | null;
    totalHoldingCount: number;
    valuedHoldingCount: number;
    holdings: PortfolioNetworkHolding[];
}

interface Props {
    data: PortfolioNetworkData;
    language?: string;
}

interface NetworkNode {
    id: string;
    label: string;
    value: number | null;
    color: string;
    holdings: PortfolioNetworkHolding[];
    kind: "stock" | "industry" | "unlisted";
}

interface PositionedNode extends NetworkNode {
    x: number;
    y: number;
    r: number;
}

const COLORS = [
    "#287BD1",
    "#16A879",
    "#E978A2",
    "#ED7137",
    "#7754BD",
    "#E5484D",
    "#008C28",
    "#159FA8",
    "#E4A000",
    "#5267C7",
];

function getIndustryColor(id: string | null): string {
    if (!id) return "#94A3B8";

    let hash = 0;

    for (let i = 0; i < id.length; i++) {
        hash = (hash * 31 + id.charCodeAt(i)) | 0;
    }

    return COLORS[Math.abs(hash) % COLORS.length];
}

function sumMarketValue(
    holdings: PortfolioNetworkHolding[]
): number | null {
    const valued = holdings.filter(
        h => h.marketValue !== null && h.marketValue >= 0
    );

    if (valued.length === 0) return null;

    return valued.reduce(
        (sum, h) => sum + (h.marketValue ?? 0),
        0
    );
}

function applyCoverage(
    nodes: NetworkNode[],
    coverage: number
): NetworkNode[] {
    const sorted = [...nodes].sort(
        (a, b) => (b.value ?? -1) - (a.value ?? -1)
    );

    if (coverage === 100) return sorted;

    const total = sorted.reduce(
        (sum, n) => sum + Math.max(0, n.value ?? 0),
        0
    );

    const target = total * coverage / 100;

    const result: NetworkNode[] = [];

    let accumulated = 0;
    let cutoff: number | null = null;

    for (const node of sorted) {
        const value = node.value ?? 0;

        if (value <= 0) break;

        if (accumulated >= target && value !== cutoff) {
            break;
        }

        result.push(node);

        accumulated += value;
        cutoff = value;
    }

    return result;
}

function packNodes(
    nodes: NetworkNode[]
): PositionedNode[] {
    const maxValue = Math.max(
        1,
        ...nodes.map(n => n.value ?? 0)
    );

    const positioned: PositionedNode[] = [];

    const sorted = [...nodes].sort(
        (a, b) => (b.value ?? -1) - (a.value ?? -1)
    );

    for (const node of sorted) {
        const r =
            node.value === null
                ? node.kind === "unlisted" ? 27 : 10
                : node.value === 0
                    ? 5
                    : 85 * Math.sqrt(node.value / maxValue);

        let placed = false;

        for (let step = 0; step < 12000; step++) {
            const angle = step * 2.39996323;
            const distance = 5 * Math.sqrt(step);

            const x = Math.cos(angle) * distance;
            const y = Math.sin(angle) * distance;

            const overlaps = positioned.some(p => {
                const dx = x - p.x;
                const dy = y - p.y;

                const minDistance = r + p.r + 10;

                return dx * dx + dy * dy
                    < minDistance * minDistance;
            });

            if (!overlaps) {
                positioned.push({
                    ...node,
                    x,
                    y,
                    r,
                });

                placed = true;
                break;
            }
        }

        if (!placed) {
            const right = Math.max(
                0,
                ...positioned.map(p => p.x + p.r)
            );

            positioned.push({
                ...node,
                x: right + r + 10,
                y: 0,
                r,
            });
        }
    }

    return positioned;
}

export function PortfolioNetwork({
    data,
    language = "fa",
}: Props) {
    const fa = language.startsWith("fa");

    const locale = fa ? "fa-IR" : "en-US";

    const [mode, setMode] =
        useState<"stock" | "industry">("stock");

    const [coverage, setCoverage] = useState(50);

    const [selectedId, setSelectedId] =
        useState<string | null>(null);

    const svgId = useId().replace(/:/g, "");

    const formatValue = (value: number | null) => {
        if (value === null) {
            return fa ? "نامشخص" : "Unknown";
        }

        return (
            (value / 1e13).toLocaleString(locale, {
                maximumFractionDigits: 2,
            }) + (fa ? " همت" : " T toman")
        );
    };

    const nodes = useMemo(() => {
        const listed = data.holdings.filter(
            h => h.listedCompanyId !== null
        );

        const unlisted = data.holdings.filter(
            h => h.listedCompanyId === null
        );

        let items: NetworkNode[] = [];

        if (mode === "stock") {
            items = listed.map(h => ({
                id: `stock-${h.holdingAssetId}`,
                label: h.symbol || h.companyName,
                value: h.marketValue,
                color: getIndustryColor(h.industryId),
                holdings: [h],
                kind: "stock",
            }));
        } else {
            const groups = new Map<
                string,
                PortfolioNetworkHolding[]
            >();

            for (const h of listed) {
                const key = h.industryId || "unknown";

                const group = groups.get(key) ?? [];

                group.push(h);

                groups.set(key, group);
            }

            items = Array.from(groups.entries()).map(
                ([id, holdings]) => ({
                    id: `industry-${id}`,

                    label:
                        holdings[0].industryName ||
                        (fa ? "صنعت نامشخص" : "Unknown industry"),

                    value: sumMarketValue(holdings),

                    color: getIndustryColor(
                        holdings[0].industryId
                    ),

                    holdings,

                    kind: "industry",
                })
            );
        }

        const visible = applyCoverage(items, coverage);

        if (unlisted.length > 0) {
            visible.push({
                id: "unlisted",
                label: fa ? "غیربورسی" : "Unlisted",
                value: sumMarketValue(unlisted),
                color: "#C58B24",
                holdings: unlisted,
                kind: "unlisted",
            });
        }

        return packNodes(visible);
    }, [data.holdings, mode, coverage, fa]);

    const selected = nodes.find(
        n => n.id === selectedId
    );

    const minX = Math.min(
        -180,
        ...nodes.map(n => n.x - n.r - 25)
    );

    const maxX = Math.max(
        180,
        ...nodes.map(n => n.x + n.r + 25)
    );

    const minY = Math.min(
        -140,
        ...nodes.map(n => n.y - n.r - 25)
    );

    const maxY = Math.max(
        140,
        ...nodes.map(n => n.y + n.r + 25)
    );

    return (
        <div
            className="space-y-4 rounded-xl border bg-card p-4"
            dir={fa ? "rtl" : "ltr"}
        >
            <div className="flex flex-wrap items-center justify-between gap-3">

                <div>
                    <h2 className="text-xl font-bold">
                        {data.symbol}
                    </h2>

                    <div className="text-sm text-muted-foreground">
                        {data.companyName}
                        {" | "}
                        {data.periodEndDate}
                    </div>
                </div>

                <div className="flex rounded-lg border p-1">

                    <button
                        type="button"
                        onClick={() => {
                            setMode("stock");
                            setSelectedId(null);
                        }}
                        className={`rounded-md px-4 py-2 text-sm ${
                            mode === "stock"
                                ? "bg-primary text-primary-foreground"
                                : "hover:bg-muted"
                        }`}
                    >
                        {fa ? "نماد" : "Stock"}
                    </button>

                    <button
                        type="button"
                        onClick={() => {
                            setMode("industry");
                            setSelectedId(null);
                        }}
                        className={`rounded-md px-4 py-2 text-sm ${
                            mode === "industry"
                                ? "bg-primary text-primary-foreground"
                                : "hover:bg-muted"
                        }`}
                    >
                        {fa ? "صنعت" : "Industry"}
                    </button>

                </div>

            </div>

            <div className="space-y-2">

                <div className="flex justify-between text-sm font-medium">
                    <span>
                        {fa
                            ? "درصد پوشش ارزش پرتفوی"
                            : "Portfolio value coverage"}
                    </span>

                    <span>{coverage}%</span>
                </div>

                <input
                    type="range"
                    min={10}
                    max={100}
                    step={5}
                    value={coverage}
                    aria-label={
                        fa ? "درصد پوشش" : "Coverage"
                    }
                    onChange={e =>
                        setCoverage(Number(e.target.value))
                    }
                    className="w-full cursor-pointer accent-primary"
                />

            </div>

            <svg
                className="h-[480px] w-full overflow-visible"
                viewBox={`${minX} ${minY} ${maxX - minX} ${maxY - minY}`}
            >
                <defs>

                    <filter
                        id={`${svgId}-glow`}
                        x="-100%"
                        y="-100%"
                        width="300%"
                        height="300%"
                    >
                        <feGaussianBlur stdDeviation="5" />
                    </filter>

                    <radialGradient
                        id={`${svgId}-shine`}
                        cx="30%"
                        cy="20%"
                        r="90%"
                    >
                        <stop
                            offset="0%"
                            stopColor="#ffffff"
                            stopOpacity="0.35"
                        />

                        <stop
                            offset="55%"
                            stopColor="#ffffff"
                            stopOpacity="0"
                        />

                        <stop
                            offset="100%"
                            stopColor="#000000"
                            stopOpacity="0.14"
                        />
                    </radialGradient>

                </defs>

                {nodes.map(node => (
                    <g
                        key={node.id}
                        transform={`translate(${node.x}, ${node.y})`}
                        role="button"
                        tabIndex={0}
                        aria-label={node.label}
                        onClick={() => setSelectedId(node.id)}
                        onKeyDown={e => {
                            if (
                                e.key === "Enter" ||
                                e.key === " "
                            ) {
                                e.preventDefault();
                                setSelectedId(node.id);
                            }
                        }}
                        className="cursor-pointer outline-none"
                    >
                        <title>
                            {node.label}
                            {" | "}
                            {formatValue(node.value)}
                        </title>

                        <circle
                            r={node.r + 4}
                            fill={node.color}
                            opacity={0.22}
                            filter={`url(#${svgId}-glow)`}
                        />

                        <circle
                            r={node.r}
                            fill={node.color}
                            stroke="#ffffff"
                            strokeWidth={1.2}
                            strokeDasharray={
                                node.value === null
                                    ? "4 3"
                                    : undefined
                            }
                        />

                        <circle
                            r={node.r}
                            fill={`url(#${svgId}-shine)`}
                            pointerEvents="none"
                        />

                        {selectedId === node.id && (
                            <circle
                                r={node.r + 4}
                                fill="none"
                                stroke="currentColor"
                                strokeWidth={1.5}
                            />
                        )}

                        {node.r >= 17 && (
                            <text
                                textAnchor="middle"
                                dominantBaseline="central"
                                fill="#ffffff"                                
                                stroke="#1e293b"                                
                                strokeWidth={2.5}                                
                                strokeLinejoin="round"                                
                                paintOrder="stroke fill"
                                fontSize={
                                    Math.min(14, node.r / 2)
                                }
                                fontWeight={600}
                                pointerEvents="none"
                            >
                                {node.label.length > 12
                                    ? node.label.slice(0, 12) + "…"
                                    : node.label}
                            </text>
                        )}

                    </g>
                ))}

            </svg>

            {selected && (
                <div className="space-y-3 rounded-lg border p-3">

                    <div className="flex justify-between gap-2">

                        <div>
                            <div className="font-bold">
                                {selected.label}
                            </div>

                            <div className="text-sm text-muted-foreground">
                                {formatValue(selected.value)}
                            </div>
                        </div>

                        <button
                            type="button"
                            onClick={() => setSelectedId(null)}
                            className="px-2 text-lg"
                            aria-label={fa ? "بستن" : "Close"}
                        >
                            ×
                        </button>

                    </div>

                    <div className="max-h-60 overflow-y-auto">

                        {selected.holdings.map(h => (
                            <div
                                key={h.holdingAssetId}
                                className="flex justify-between gap-3 border-b py-2 text-sm"
                            >
                                <span>
                                    {h.symbol || h.companyName}
                                </span>

                                <span>
                                    {formatValue(h.marketValue)}
                                </span>
                            </div>
                        ))}

                    </div>

                </div>
            )}

        </div>
    );
}

export default PortfolioNetwork;