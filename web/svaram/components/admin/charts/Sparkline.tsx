import React from 'react';

export interface SparklinePoint {
  label: string;
  value: number;
}

export interface SparklineProps {
  data: SparklinePoint[];
  height?: number;
  width?: number;
  strokeColor?: string;
  fillColor?: string;
  baselineValue?: number;
  valueFormatter?: (v: number) => string;
  accessibleTitle: string;
  accessibleDesc?: string;
}

export function Sparkline({
  data,
  height = 64,
  width = 300,
  strokeColor = '#10b981', // emerald-500
  fillColor = 'rgba(16, 185, 129, 0.1)',
  baselineValue,
  valueFormatter = (v) => v.toString(),
  accessibleTitle,
  accessibleDesc,
}: SparklineProps) {
  if (!data || data.length === 0) {
    return (
      <div className="flex h-16 items-center justify-center rounded border border-dashed border-stone-800 text-xs text-stone-500">
        No trend data available
      </div>
    );
  }

  const values = data.map((d) => d.value);
  let min = Math.min(...values);
  let max = Math.max(...values);

  if (baselineValue !== undefined) {
    min = Math.min(min, baselineValue);
    max = Math.max(max, baselineValue);
  }

  // Prevent division by zero if all values are equal
  if (min === max) {
    min -= 1;
    max += 1;
  }

  const paddingY = 8;
  const paddingX = 4;
  const chartHeight = height - paddingY * 2;
  const chartWidth = width - paddingX * 2;

  const points = data.map((d, i) => {
    const x = paddingX + (i / Math.max(1, data.length - 1)) * chartWidth;
    const normalizedY = (d.value - min) / (max - min);
    const y = paddingY + chartHeight - normalizedY * chartHeight;
    return { x, y, ...d };
  });

  const pathD = points.reduce((acc, curr, i) => {
    return i === 0 ? `M ${curr.x} ${curr.y}` : `${acc} L ${curr.x} ${curr.y}`;
  }, '');

  const areaD = `${pathD} L ${points[points.length - 1].x} ${height - paddingY} L ${points[0].x} ${height - paddingY} Z`;

  let baselineY: number | null = null;
  if (baselineValue !== undefined) {
    const normalizedBaseline = (baselineValue - min) / (max - min);
    baselineY = paddingY + chartHeight - normalizedBaseline * chartHeight;
  }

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

        {/* Baseline reference line if specified */}
        {baselineY !== null && (
          <line
            x1={paddingX}
            y1={baselineY}
            x2={width - paddingX}
            y2={baselineY}
            stroke="#f59e0b"
            strokeDasharray="4 4"
            strokeWidth="1"
            opacity="0.6"
          />
        )}

        {/* Shaded Area */}
        <path d={areaD} fill={fillColor} />

        {/* Stroke Line */}
        <path
          d={pathD}
          fill="none"
          stroke={strokeColor}
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
        />

        {/* End dot */}
        {points.length > 0 && (
          <circle
            cx={points[points.length - 1].x}
            cy={points[points.length - 1].y}
            r="3.5"
            fill={strokeColor}
            className="animate-pulse"
          />
        )}
      </svg>

      {/* Screen-reader accessible data table fallback */}
      <table className="sr-only">
        <caption>{accessibleTitle}</caption>
        <thead>
          <tr>
            <th scope="col">Date/Period</th>
            <th scope="col">Value</th>
          </tr>
        </thead>
        <tbody>
          {data.map((d, i) => (
            <tr key={i}>
              <td>{d.label}</td>
              <td>{valueFormatter(d.value)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
