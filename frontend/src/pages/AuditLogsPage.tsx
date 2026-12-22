import { useEffect, useState } from 'react';
import { Eye, FileSearch } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { AUDIT_ACTION_VI, ENTITY_NAME_VI, viEnum } from '../lib/viLabels';
import { Modal } from '../components/DetailModal';
import type { AuditLogItem } from '../types/api';

const formatJsonPretty = (raw?: string | null) => {
  if (!raw) return '— (Không có)';
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
};

export function AuditLogsPage() {
  const [logs, setLogs] = useState<AuditLogItem[]>([]);
  const [selectedLog, setSelectedLog] = useState<AuditLogItem | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    void (async () => {
      try {
        const { data } = await api.get<AuditLogItem[]>('/audit-logs?take=100');
        setLogs(data);
      } catch (err) {
        setError(extractApiError(err));
      }
    })();
  }, []);

  return (
    <div className="space-y-5">
      <div>
        <h1 className="text-xl font-bold text-slate-900 flex items-center gap-2">
          <FileSearch className="w-5 h-5 text-[#0B3D91]" />
          Nhật ký Audit Trail bất biến (BR-14 — Điều 4.6–7 QĐ 686)
        </h1>
        <p className="text-sm text-slate-500 mt-0.5">
          Ghi vết toàn bộ thao tác quản trị, phân quyền, ủy quyền và biến động tài sản phục vụ kiểm tra nội bộ (bất biến, không cho sửa/xóa).
        </p>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}

      <div className="bg-white rounded-xl border border-slate-200 overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
              <tr>
                <th className="px-4 py-3">Thời gian</th>
                <th className="px-4 py-3">Người thao tác</th>
                <th className="px-4 py-3">Hành động</th>
                <th className="px-4 py-3">Đối tượng</th>
                <th className="px-4 py-3">Tóm tắt thay đổi</th>
                <th className="px-4 py-3 text-right">Chi tiết</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {logs.map((log) => (
                <tr key={log.id} className="hover:bg-slate-50/70 transition-colors">
                  <td className="px-4 py-3 text-xs text-slate-500 whitespace-nowrap tabular-nums">
                    {new Date(log.occurredAt).toLocaleString('vi-VN')}
                  </td>
                  <td className="px-4 py-3 text-xs whitespace-nowrap">
                    <div className="font-semibold text-slate-800">{log.actorName}</div>
                    <div className="font-mono text-slate-400">{log.actorCode}</div>
                  </td>
                  <td className="px-4 py-3 whitespace-nowrap">
                    <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-blue-50 text-[#0B3D91] border border-blue-200 rounded-full">
                      {viEnum(log.action, AUDIT_ACTION_VI)}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-xs text-slate-600 whitespace-nowrap">{viEnum(log.entityName, ENTITY_NAME_VI)}</td>
                  <td className="px-4 py-3 text-[11px] font-mono text-slate-600 max-w-md truncate">
                    {log.afterJson ?? log.beforeJson ?? '—'}
                  </td>
                  <td className="px-4 py-3 text-right whitespace-nowrap">
                    <button onClick={() => setSelectedLog(log)} title="Xem chi tiết thay đổi" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                      <Eye className="w-4 h-4" />
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {selectedLog && (
        <Modal
          title={`Chi tiết nhật ký: ${viEnum(selectedLog.action, AUDIT_ACTION_VI)}`}
          subtitle={`${new Date(selectedLog.occurredAt).toLocaleString('vi-VN')} · ${selectedLog.actorName} (${selectedLog.actorCode})`}
          onClose={() => setSelectedLog(null)}
          maxWidthClass="max-w-3xl"
        >
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-3.5 rounded-lg">
            <div><span className="text-slate-500">Đối tượng:</span> <strong>{viEnum(selectedLog.entityName, ENTITY_NAME_VI)}</strong></div>
            <div><span className="text-slate-500">Mã định danh (ID):</span> <span className="font-mono">{selectedLog.entityId}</span></div>
            <div><span className="text-slate-500">Số chứng từ tham chiếu:</span> <strong>{selectedLog.documentRefNo ?? '—'}</strong></div>
            <div><span className="text-slate-500">Ký thay ủy quyền:</span> <strong>{selectedLog.actedAsDelegateForId ? 'Có (BR-16)' : 'Trực tiếp'}</strong></div>
          </div>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
            <div>
              <div className="text-xs font-bold text-slate-700 mb-1">Dữ liệu Trước thay đổi</div>
              <pre className="p-3 bg-slate-900 text-slate-100 rounded-lg text-[11px] overflow-x-auto max-h-64">
                {formatJsonPretty(selectedLog.beforeJson)}
              </pre>
            </div>
            <div>
              <div className="text-xs font-bold text-slate-700 mb-1">Dữ liệu Sau thay đổi</div>
              <pre className="p-3 bg-slate-900 text-emerald-200 rounded-lg text-[11px] overflow-x-auto max-h-64">
                {formatJsonPretty(selectedLog.afterJson)}
              </pre>
            </div>
          </div>
        </Modal>
      )}
    </div>
  );
}
