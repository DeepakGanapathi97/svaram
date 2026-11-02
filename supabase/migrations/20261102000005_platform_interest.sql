-- Migration 20261102000005_platform_interest.sql
-- WEB-04: Platform interest tracking for profiles (Windows waitlist & client analytics)

ALTER TABLE public.profiles
    ADD COLUMN IF NOT EXISTS platform_interest TEXT CHECK (platform_interest IN ('macOS', 'Android', 'Windows'));

-- Allow authenticated users to update their own platform_interest
GRANT UPDATE (platform_interest) ON public.profiles TO authenticated;

-- Index for admin growth analytics
CREATE INDEX IF NOT EXISTS idx_profiles_platform_interest ON public.profiles(platform_interest);
