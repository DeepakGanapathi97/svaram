FROM oven/bun:1.1-alpine AS base
WORKDIR /app

COPY package.json bun.lock* ./
RUN bun install --frozen-lockfile

COPY . .
RUN bun run build

EXPOSE 8080
ENV PORT=8080
CMD ["bun", "dist/index.js"]
