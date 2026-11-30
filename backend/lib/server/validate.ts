import 'server-only';
import { z } from 'zod';
import { AppError } from './errors';

export const AppCategoryEnum = z.enum([
  'ide',
  'chat',
  'email',
  'document',
  'terminal',
  'browser',
  'other',
]);

export const OutputModeEnum = z.enum([
  'default',
  'smart',
  'smart_contextual',
  'polish',
  'direct',
  'structured_prompt',
  'key_points',
  'formal',
  'short',
  'long',
]);

export const PlatformEnum = z.enum([
  'macOS',
  'Android',
  'Windows',
  'Web',
]);

export const DictationAppContextSchema = z
  .object({
    name: z.string().max(80).optional(),
    category: AppCategoryEnum.default('other'),
    bundle_id: z.string().max(120).optional(),
  })
  .strict();

export const DictationMetaSchema = z
  .object({
    mode: OutputModeEnum.default('smart'),
    style_preset_id: z.string().max(64).optional(),
    custom_style: z.string().max(1000).optional(),
    app_context: DictationAppContextSchema.optional(),
    surrounding_text: z.string().max(1500).optional(),
    dictionary: z
      .array(z.string().max(48))
      .max(200)
      .default([]),
    estimated_seconds: z.number().int().positive().max(600).optional(),
    platform: PlatformEnum.default('macOS'),
    client_version: z.string().max(32).default('1.0.0'),
  })
  .strict();

export type DictationMeta = z.infer<typeof DictationMetaSchema>;

export const TransformRequestSchema = z
  .object({
    text: z.string().min(1, 'Text to transform cannot be empty').max(10000, 'Text exceeds maximum limit of 10,000 characters'),
    target_mode: z.string().max(64).default('smart'),
    style_preset_id: z.string().max(64).optional(),
    custom_style: z.string().max(1000).optional(),
    app_context: DictationAppContextSchema.optional(),
    surrounding_text: z.string().max(1500).optional(),
    dictionary: z.array(z.string().max(48)).max(200).default([]),
  })
  .strict();

export type TransformRequest = z.infer<typeof TransformRequestSchema>;

export const TopupRequestSchema = z
  .object({
    amount_paise: z.number().int().min(1000).max(1000000),
  })
  .strict();

export type TopupRequest = z.infer<typeof TopupRequestSchema>;

export const MetricsRequestSchema = z
  .object({
    insertion_outcome: z.string().max(64).optional(),
    client_timings: z.record(z.string(), z.number()).optional(),
    timings: z.record(z.string(), z.number()).optional(),
    network: z.string().max(32).optional(),
    network_type: z.string().max(32).optional(),
    connection_reused: z.boolean().optional(),
  })
  .strict();

export type MetricsRequest = z.infer<typeof MetricsRequestSchema>;

export function validateSchema<TOut, TDef extends z.ZodTypeDef = z.ZodTypeDef, TIn = unknown>(
  schema: z.ZodType<TOut, TDef, TIn>,
  data: unknown
): TOut {
  const result = schema.safeParse(data);
  if (!result.success) {
    const errorDetails = result.error.errors.map((e) => ({
      field: e.path.join('.'),
      message: e.message,
    }));
    throw new AppError('INVALID_REQUEST', 'Request validation failed', errorDetails);
  }
  return result.data;
}
