import { Link } from 'react-router-dom';
import { ShieldOff } from 'lucide-react';

export function ForbiddenPage() {
  return (
    <div className="min-h-[65vh] flex flex-col items-center justify-center text-center px-4">
      <div className="w-16 h-16 rounded-2xl bg-rose-100 text-rose-700 flex items-center justify-center mb-4">
        <ShieldOff className="w-8 h-8" />
      </div>
      <h1 className="text-2xl font-bold text-slate-900">403 — Không có quyền truy cập</h1>
      <p className="text-sm text-slate-500 mt-2 max-w-md">
        Vai trò hiện tại của tài khoản không được phép truy cập khu vực này theo Quy chế phân quyền QĐ 686/QĐ-ĐHNT.
      </p>
      <Link
        to="/"
        className="mt-5 px-4 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg hover:bg-[#072A66]"
      >
        Quay về Tổng quan
      </Link>
    </div>
  );
}
