import express from 'express';
import cors from 'cors';
import dotenv from 'dotenv';
import { healthRouter } from './routes/health';
import { transcribeRouter } from './routes/transcribe';

dotenv.config();

const app = express();
const port = process.env.PORT || 8080;

// Enable CORS for client applications
app.use(cors({
  origin: '*',
  methods: ['GET', 'POST', 'PUT', 'DELETE', 'OPTIONS'],
  allowedHeaders: ['Content-Type', 'Authorization'],
}));

// Payload parsing (supporting audio base64 up to 50MB)
app.use(express.json({ limit: '50mb' }));
app.use(express.urlencoded({ extended: true, limit: '50mb' }));

// Mount routes
app.use('/api', healthRouter);
app.use('/api', transcribeRouter);

// Root greeting
app.get('/', (_req, res) => {
  res.json({
    app: 'Svaram Unified Backend Gateway',
    version: '1.0.0',
    documentation: 'https://svaram.in/api/docs',
    status: 'ONLINE',
  });
});

app.listen(port, () => {
  console.log(`[Svaram Backend] Server listening on port ${port}`);
});

export default app;
