'use client';

import React, { useState } from 'react';
import { useRouter } from 'next/navigation';
import {
  approveUserAction,
  rejectUserAction,
  suspendUserAction,
  reactivateUserAction,
  grantFoundingCreditAction,
  adjustUserMinutesAction,
} from '@/lib/server/admin/actions';
import { CheckCircle2, XCircle, AlertTriangle, ShieldCheck, PlusCircle, MinusCircle } from 'lucide-react';

interface UserActionsProps {
  userId: string;
  status: string;
}

export function UserActions({ userId, status }: UserActionsProps) {
  const router = useRouter();

  const [isLoading, setIsLoading] = useState(false);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [successMsg, setSuccessMsg] = useState<string | null>(null);

  // Modal / Input states
  const [showRejectModal, setShowRejectModal] = useState(false);
  const [showSuspendModal, setShowSuspendModal] = useState(false);
  const [showAdjustModal, setShowAdjustModal] = useState(false);
  const [reason, setReason] = useState('');
  const [adjustMinutes, setAdjustMinutes] = useState(30);

  function clearNotifications() {
    setErrorMsg(null);
    setSuccessMsg(null);
  }

  async function handleApprove() {
    clearNotifications();
    setIsLoading(true);
    try {
      await approveUserAction(userId);
      setSuccessMsg('User approved successfully. 60 trial minutes granted.');
      router.refresh();
    } catch (err: any) {
      setErrorMsg(err.message || 'Failed to approve user');
    } finally {
      setIsLoading(false);
    }
  }

  async function handleReject() {
    if (reason.trim().length < 3) {
      setErrorMsg('Reason must be at least 3 characters');
      return;
    }
    clearNotifications();
    setIsLoading(true);
    try {
      await rejectUserAction(userId, reason);
      setShowRejectModal(false);
      setReason('');
      setSuccessMsg('User registration rejected.');
      router.refresh();
    } catch (err: any) {
      setErrorMsg(err.message || 'Failed to reject user');
    } finally {
      setIsLoading(false);
    }
  }

  async function handleSuspend() {
    if (reason.trim().length < 3) {
      setErrorMsg('Reason must be at least 3 characters');
      return;
    }
    clearNotifications();
    setIsLoading(true);
    try {
      await suspendUserAction(userId, reason);
      setShowSuspendModal(false);
      setReason('');
      setSuccessMsg('Account and wallet suspended.');
      router.refresh();
    } catch (err: any) {
      setErrorMsg(err.message || 'Failed to suspend account');
    } finally {
      setIsLoading(false);
    }
  }

  async function handleReactivate() {
    clearNotifications();
    setIsLoading(true);
    try {
      await reactivateUserAction(userId, 'Account reactivated by administrator');
      setSuccessMsg('Account reactivated.');
      router.refresh();
    } catch (err: any) {
      setErrorMsg(err.message || 'Failed to reactivate account');
    } finally {
      setIsLoading(false);
    }
  }

  async function handleFoundingCredit() {
    clearNotifications();
    setIsLoading(true);
    try {
      await grantFoundingCreditAction(userId);
      setSuccessMsg('Granted ₹100 founding credit (100 paid minutes).');
      router.refresh();
    } catch (err: any) {
      setErrorMsg(err.message || 'Failed to grant founding credit');
    } finally {
      setIsLoading(false);
    }
  }

  async function handleAdjustMinutes(e: React.FormEvent) {
    e.preventDefault();
    if (reason.trim().length < 3) {
      setErrorMsg('A valid reason of at least 3 characters is required');
      return;
    }
    clearNotifications();
    setIsLoading(true);
    try {
      await adjustUserMinutesAction(userId, adjustMinutes, reason);
      setShowAdjustModal(false);
      setReason('');
      setSuccessMsg(`Wallet adjusted by ${adjustMinutes > 0 ? '+' : ''}${adjustMinutes} minutes.`);
      router.refresh();
    } catch (err: any) {
      setErrorMsg(err.message || 'Failed to adjust wallet minutes');
    } finally {
      setIsLoading(false);
    }
  }

  return (
    <div className="space-y-4">
      {/* Alert Notices */}
      {errorMsg && (
        <div className="p-3 bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs rounded-xl flex items-center gap-2">
          <AlertTriangle className="w-4 h-4 shrink-0" />
          <span>{errorMsg}</span>
        </div>
      )}
      {successMsg && (
        <div className="p-3 bg-emerald-500/10 border border-emerald-500/30 text-emerald-300 text-xs rounded-xl flex items-center gap-2">
          <CheckCircle2 className="w-4 h-4 shrink-0" />
          <span>{successMsg}</span>
        </div>
      )}

      {/* Action Buttons Grid */}
      <div className="flex flex-wrap gap-2.5">
        {status === 'pending_approval' && (
          <>
            <button
              onClick={handleApprove}
              disabled={isLoading}
              className="px-4 py-2 bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-semibold rounded-xl transition-colors disabled:opacity-50 flex items-center gap-1.5 shadow-lg shadow-emerald-600/10"
            >
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>Approve (Grant 60 Min)</span>
            </button>

            <button
              onClick={() => {
                clearNotifications();
                setShowRejectModal(true);
              }}
              disabled={isLoading}
              className="px-4 py-2 bg-neutral-800 hover:bg-neutral-700 text-neutral-300 text-xs font-semibold rounded-xl transition-colors disabled:opacity-50 flex items-center gap-1.5"
            >
              <XCircle className="w-3.5 h-3.5" />
              <span>Reject</span>
            </button>
          </>
        )}

        {status === 'approved' && (
          <button
            onClick={() => {
              clearNotifications();
              setShowSuspendModal(true);
            }}
            disabled={isLoading}
            className="px-4 py-2 bg-rose-950/40 hover:bg-rose-900/60 text-rose-300 border border-rose-800/40 text-xs font-semibold rounded-xl transition-colors disabled:opacity-50 flex items-center gap-1.5"
          >
            <AlertTriangle className="w-3.5 h-3.5" />
            <span>Suspend User</span>
          </button>
        )}

        {(status === 'suspended' || status === 'rejected') && (
          <button
            onClick={handleReactivate}
            disabled={isLoading}
            className="px-4 py-2 bg-amber-500 hover:bg-amber-400 text-neutral-950 text-xs font-semibold rounded-xl transition-colors disabled:opacity-50 flex items-center gap-1.5"
          >
            <ShieldCheck className="w-3.5 h-3.5" />
            <span>Reactivate Account</span>
          </button>
        )}

        <button
          onClick={handleFoundingCredit}
          disabled={isLoading}
          className="px-4 py-2 bg-neutral-800 hover:bg-neutral-700 text-amber-400 border border-amber-500/20 text-xs font-semibold rounded-xl transition-colors disabled:opacity-50 flex items-center gap-1.5"
        >
          <span>Grant ₹100 Founding Credit</span>
        </button>

        <button
          onClick={() => {
            clearNotifications();
            setShowAdjustModal(true);
          }}
          disabled={isLoading}
          className="px-4 py-2 bg-neutral-800 hover:bg-neutral-700 text-neutral-200 text-xs font-semibold rounded-xl transition-colors disabled:opacity-50 flex items-center gap-1.5"
        >
          <span>Adjust Minutes</span>
        </button>
      </div>

      {/* Reject Modal */}
      {showRejectModal && (
        <div className="p-4 bg-neutral-900 border border-neutral-800 rounded-2xl space-y-3 mt-4">
          <div className="text-xs font-semibold text-neutral-200">Reject User Registration</div>
          <input
            type="text"
            placeholder="Reason for rejection (e.g. invalid details, duplicate)..."
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            className="w-full px-3 py-2 bg-neutral-950 border border-neutral-800 rounded-xl text-xs text-neutral-200 focus:outline-none focus:border-amber-500"
          />
          <div className="flex justify-end gap-2">
            <button
              onClick={() => setShowRejectModal(false)}
              className="px-3 py-1.5 text-xs text-neutral-400 hover:text-neutral-200"
            >
              Cancel
            </button>
            <button
              onClick={handleReject}
              disabled={isLoading}
              className="px-4 py-1.5 bg-rose-600 hover:bg-rose-500 text-white text-xs font-semibold rounded-xl"
            >
              Confirm Rejection
            </button>
          </div>
        </div>
      )}

      {/* Suspend Modal */}
      {showSuspendModal && (
        <div className="p-4 bg-neutral-900 border border-neutral-800 rounded-2xl space-y-3 mt-4">
          <div className="text-xs font-semibold text-rose-400">Suspend User Account</div>
          <p className="text-[11px] text-neutral-400">
            Suspending will freeze their wallet balance and refuse further dictation requests immediately.
          </p>
          <input
            type="text"
            placeholder="Reason for suspension (e.g. Terms violation, payment dispute)..."
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            className="w-full px-3 py-2 bg-neutral-950 border border-neutral-800 rounded-xl text-xs text-neutral-200 focus:outline-none focus:border-rose-500"
          />
          <div className="flex justify-end gap-2">
            <button
              onClick={() => setShowSuspendModal(false)}
              className="px-3 py-1.5 text-xs text-neutral-400 hover:text-neutral-200"
            >
              Cancel
            </button>
            <button
              onClick={handleSuspend}
              disabled={isLoading}
              className="px-4 py-1.5 bg-rose-600 hover:bg-rose-500 text-white text-xs font-semibold rounded-xl"
            >
              Confirm Suspension
            </button>
          </div>
        </div>
      )}

      {/* Adjust Minutes Modal */}
      {showAdjustModal && (
        <form onSubmit={handleAdjustMinutes} className="p-4 bg-neutral-900 border border-neutral-800 rounded-2xl space-y-3 mt-4">
          <div className="text-xs font-semibold text-neutral-200">Adjust Wallet Minutes</div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="text-[11px] text-neutral-400 block mb-1">
                Minutes Delta (+ or -)
              </label>
              <input
                type="number"
                step="1"
                value={adjustMinutes}
                onChange={(e) => setAdjustMinutes(parseInt(e.target.value, 10) || 0)}
                className="w-full px-3 py-2 bg-neutral-950 border border-neutral-800 rounded-xl text-xs text-neutral-200 font-mono focus:outline-none focus:border-amber-500"
              />
              <div className="text-[10px] text-neutral-500 mt-1 font-mono">
                Value: ₹{adjustMinutes} ({Math.round(adjustMinutes * 60)} seconds)
              </div>
            </div>

            <div>
              <label className="text-[11px] text-neutral-400 block mb-1">
                Reason (Audited)
              </label>
              <input
                type="text"
                placeholder="Reason (e.g. customer goodwill, support)..."
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                className="w-full px-3 py-2 bg-neutral-950 border border-neutral-800 rounded-xl text-xs text-neutral-200 focus:outline-none focus:border-amber-500"
              />
            </div>
          </div>

          <div className="flex justify-end gap-2 pt-2 border-t border-neutral-800">
            <button
              type="button"
              onClick={() => setShowAdjustModal(false)}
              className="px-3 py-1.5 text-xs text-neutral-400 hover:text-neutral-200"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={isLoading}
              className="px-4 py-1.5 bg-amber-500 hover:bg-amber-400 text-neutral-950 text-xs font-semibold rounded-xl"
            >
              Apply Adjustment
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
