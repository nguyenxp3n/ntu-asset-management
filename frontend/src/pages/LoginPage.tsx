import React, { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ExternalLink, Globe, KeyRound, Landmark, Lock, ShieldAlert, User } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { api, extractApiError } from '../lib/api';

interface SsoConfig {
  enabled: boolean;
  providerName: string;
  authorizeUrl?: string | null;
  allowedEmailDomain: string;
}

export function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [ssoConfig, setSsoConfig] = useState<SsoConfig | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    void api
      .get<SsoConfig>('/auth/sso/config')
      .then((res) => setSsoConfig(res.data))
      .catch(() => setSsoConfig(null));
  }, []);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const res = await login(identifier.trim(), password);
      if (res.requirePasswordChange) {
        navigate('/change-password', { replace: true });
      } else {
        navigate('/', { replace: true });
      }
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-100 via-blue-50/40 to-slate-100 flex items-center justify-center p-4">
      <div className="w-full max-w-4xl grid lg:grid-cols-5 bg-white rounded-2xl shadow-xl border border-slate-200 overflow-hidden">
        {/* Left branding panel */}
        <div className="lg:col-span-2 bg-[#0B3D91] text-white p-7 flex flex-col justify-between">
          <div>
            <div className="w-12 h-12 rounded-xl bg-white/15 backdrop-blur flex items-center justify-center mb-5">
              <Landmark className="w-6 h-6 text-white" />
            </div>
            <h1 className="text-xl font-bold leading-snug">
              Hệ thống Quản lý Tài sản & Thiết bị Công
            </h1>
            <p className="text-blue-100 text-sm mt-2">
              Trường Đại học Nha Trang — Xây dựng chuẩn hóa theo Quyết định số <strong>686/QĐ-ĐHNT</strong> (11/05/2026).
            </p>
          </div>

          <div className="mt-8 pt-5 border-t border-white/15 space-y-2 text-xs text-blue-100">
            <div className="flex items-start gap-2">
              <ShieldAlert className="w-4 h-4 text-teal-300 shrink-0 mt-0.5" />
              <span>
                Cổng nội bộ dành riêng cho Đơn vị, Viên chức & Người lao động Nhà trường. Không hỗ trợ tự đăng ký công khai.
              </span>
            </div>
            <div className="text-blue-200/80">
              Cấp mới / quên mật khẩu vui lòng liên hệ <strong>Phòng Hạ tầng & CNTT</strong>.
            </div>
            <Link
              to="/cong-khai-public"
              className="mt-3 inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-white/15 hover:bg-white/25 text-white font-semibold transition-colors"
            >
              <Globe className="w-3.5 h-3.5" />
              Xem Cổng Công khai Tài sản công (01–04/CKTS)
            </Link>
          </div>
        </div>

        {/* Right login form */}
        <div className="lg:col-span-3 p-7 lg:p-8 flex flex-col justify-center">
          <div className="mb-6">
            <h2 className="text-lg font-bold text-slate-900">Đăng nhập hệ thống</h2>
            <p className="text-sm text-slate-500 mt-0.5">
              Sử dụng <strong>Mã cán bộ / Mã giảng viên (MCB/MGV)</strong> hoặc Email <code>@ntu.edu.vn</code>
            </p>
          </div>

          {error && (
            <div className="mb-4 p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">
              {error}
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-4">
            <div>
              <label className="block text-sm font-medium text-slate-700 mb-1.5">
                Mã cán bộ (MCB/MGV) hoặc Email NTU
              </label>
              <div className="relative">
                <User className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
                <input
                  type="text"
                  required
                  autoComplete="username"
                  value={identifier}
                  onChange={(e) => setIdentifier(e.target.value)}
                  placeholder="VD: MCB/MGV hoặc canbo@ntu.edu.vn"
                  className="w-full pl-10 pr-3.5 py-2.5 text-sm border border-slate-300 rounded-lg focus:outline-none focus:ring-2 focus:ring-[#0B3D91]/25 focus:border-[#0B3D91]"
                />
              </div>
            </div>

            <div>
              <label className="block text-sm font-medium text-slate-700 mb-1.5">Mật khẩu</label>
              <div className="relative">
                <Lock className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
                <input
                  type="password"
                  required
                  autoComplete="current-password"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="Nhập mật khẩu"
                  className="w-full pl-10 pr-3.5 py-2.5 text-sm border border-slate-300 rounded-lg focus:outline-none focus:ring-2 focus:ring-[#0B3D91]/25 focus:border-[#0B3D91]"
                />
              </div>
            </div>

            <button
              type="submit"
              disabled={submitting}
              className="w-full py-2.5 px-4 bg-[#0B3D91] hover:bg-[#072A66] disabled:opacity-60 text-white font-semibold text-sm rounded-lg transition-colors flex items-center justify-center gap-2 cursor-pointer"
            >
              <KeyRound className="w-4 h-4" />
              {submitting ? 'Đang xác thực...' : 'Đăng nhập'}
            </button>
          </form>

          {/* SSO / OIDC Portal Integration */}
          <div className="mt-6 pt-5 border-t border-slate-200 space-y-2.5">
            {ssoConfig?.enabled && ssoConfig.authorizeUrl ? (
              <a
                href={ssoConfig.authorizeUrl}
                className="w-full py-2.5 px-4 bg-white hover:bg-slate-50 border border-slate-300 text-slate-800 font-semibold text-sm rounded-lg transition-colors flex items-center justify-center gap-2"
              >
                <ExternalLink className="w-4 h-4 text-[#0B3D91]" />
                Đăng nhập qua {ssoConfig.providerName}
              </a>
            ) : (
              <div className="rounded-lg border border-dashed border-slate-300 bg-slate-50 px-3.5 py-2.5 text-xs text-slate-600">
                <div className="font-semibold text-slate-700">
                  Cổng cán bộ NTU (SSO/OIDC)
                </div>
                <p className="mt-0.5 leading-relaxed">
                  Điểm kết nối <code>/api/auth/sso/callback</code> đã sẵn sàng. Khi Phòng HT&amp;CNTT cấp cấu hình OIDC (<code>Sso:Enabled</code>, <code>Authority</code>, <code>ClientId</code>), nút đăng nhập một lần qua <strong>canbo.ntu.edu.vn</strong> sẽ tự kích hoạt tại đây.
                </p>
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
