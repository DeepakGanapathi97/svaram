import React from 'react';

export interface BarChartItem {
  label: string;
  value: number;
  secondaryValue?: number;
  tooltip?: string;
  warning?: boolean;
}

export interface BarChartProps {
  data: BarChartItem[];
  height?: number;
  width?: number;
  barColor?: string;
  secondaryBarColor?: string;
  valueFormatter?: (v: number) => string;
  accessibleTitle: string;
  accessibleDesc?: string;
}

export function BarChart({
  data,
  height = 140,
  width = 600,
  barColor = '#3b82f6', // blue-500
  secondaryBarColor = '#ef4444', // red-500
  valueFormatter = (v) => v.toString(),
  accessibleTitle,
  accessibleDesc,
}: BarChartProps) {
  if (!data || data.length === 0) {
    return (
      <div className="flex h-32 items-center justify-center rounded border border-dashed border-stone-800 text-xs text-stone-500">
        No bar chart data available
      </div>
    );
  }

  const paddingBottom = 24;
  const paddingTop = 12;
  const paddingX = 16;
  const chartHeight = height - paddingTop - paddingBottom;
  const chartWidth = width - paddingX * 2;

  const maxVal = Math.max(
    ...data.map((d) => Math.max(d.value, d.secondaryValue || 0)),
    1
  );

  const slotWidth = chartWidth / data.length;
  const barWidth = Math.max(4, Math.min(24, slotWidth * 0.6));

  return (
    <div className="w-full">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="w-full h-auto overflow-visible"
        aria-label={accessibleTitle}
        role="img"
      >
        <title>{accessibleTitle}</title>
        {accessibleDesc && <desc>{accessibleDesc}</desc>}

        {/* Grid lines */}
        {[0, 0.5, 1].map((pct, idx) => {
          const y = paddingTop + chartHeight * (1 - pct);
          return (
            <line
              key={idx}
              x1={paddingX}
              y1={y}
              x2={width - paddingX}
              y2={y}
              stroke="#292524" // stone-800
              strokeWidth="1"
              strokeDasharray={pct > 0 ? '3 3' : 'none'}
            />
          );
        })}

        {/* Bars */}
        {data.map((item, idx) => {
          const xCenter = paddingX + idx * slotWidth + slotWidth / 2;
          const barHeight = (item.value / maxVal) * chartHeight;
          const y = paddingTop + chartHeight - barHeight;

          const hasSecondary = item.secondaryValue !== undefined;
          const secBarHeight = hasSecondary
            ? ((item.secondaryValue || 0) / maxVal) * chartHeight
            : 0;
          const secY = paddingTop + chartHeight - secBarHeight;

          const individualBarWidth = hasSecondary ? barWidth / 2 : barWidth;
          const primaryX = hasSecondary ? xCenter - individualBarWidth : xCenter - barWidth / 2;
          const secX = hasSecondary ? xCenter : xCenter;

          const primaryFill = item.warning ? '#f59e0b' : barColor;

          return (
            <g key={idx} className="group">
              <title>{item.tooltip || `${item.label}: ${valueFormatter(item.value)}`}</title>

              {/* Primary Bar */}
              <rect
                x={primaryX}
                y={y}
                width={individualBarWidth}
                height={Math.max(1, barHeight)}
                rx="2"
                fill={primaryFill}
                className="transition-opacity group-hover:opacity-80"
              />

              {/* Secondary Bar if present */}
              {hasSecondary && (
                <rect
                  x={secX}
                  y={secY}
                  width={individualBarWidth}
                  height={Math.max(1, secBarHeight)}
                  rx="2"
                  fill={secondaryBarColor}
                  className="transition-opacity group-hover:opacity-80"
                />
              )}

              {/* Label below bar */}
              {(idx % Math.ceil(data.length / 10) === 0 || idx === data.length - 1) && (
                <text
                  x={xCenter}
                  y={height - 6}
                  textAnchor="middle"
                  fill="#78716c" // stone-500
                  fontSize="10"
                  fontFamily="inherit"
                >
                  {item.label}
                </text>
              )}
            </g>
          );
        })}
      </svg>

      {/* Accessible data table fallback */}
      <table className="sr-only">
        <caption>{accessibleTitle}</caption>
        <thead>
          <tr>
            <th scope="col">Category/Date</th>
            <th scope="col">Primary Value</th>
            {data.some((d) => d.secondaryValue !== undefined) && (
              <th scope="col">Secondary Value</th>
            )}
          </tr>
        </thead>
        <tbody>
          {data.map((item, idx) => (
            <tr key={idx}>
              <td>{item.label}</td>
              <td>{valueFormatter(item.value)}</td>
              {item.secondaryValue !== undefined && (
                <td>{valueFormatter(item.secondaryValue)}</td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
