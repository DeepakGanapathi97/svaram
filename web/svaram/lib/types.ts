export type UserApprovalStatus = 'pending_approval' | 'approved' | 'restricted';
export type UserRole = 'user' | 'admin' | 'owner';

export interface UserProfile {
  id: string;
  email: string;
  full_name?: string | null;
  avatar_url?: string | null;
  created_at: string;
  updated_at: string;
  status: UserApprovalStatus;
  role: UserRole;
  approved_at?: string | null;
  platform?: string | null;
}

export interface UserWallet {
  user_id: string;
  balance_credits: number;
  free_requests_left: number;
  free_transforms_left: number;
  total_audio_seconds_used: number;
  total_requests_count: number;
  total_transforms_count: number;
  is_active: boolean;
  updated_at: string;
}

export interface AdminAuditLog {
  id: string;
  admin_id: string;
  target_user_id: string;
  action: string;
  details: Record<string, any>;
  ip_address?: string | null;
  created_at: string;
  admin_email?: string;
  target_user_email?: string;
}

export interface AdminUserData extends UserProfile {
  wallet?: UserWallet | null;
}

export interface AdminStats {
  totalUsers: number;
  pendingApprovals: number;
  approvedUsers: number;
  restrictedUsers: number;
  totalRequestsCount: number;
  totalSecondsProcessed: number;
}
