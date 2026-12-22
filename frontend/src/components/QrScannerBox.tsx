import { useEffect, useId, useRef, useState } from 'react';
import { Html5Qrcode } from 'html5-qrcode';
import { Camera, CameraOff, QrCode } from 'lucide-react';

interface QrScannerBoxProps {
  onScan: (decodedText: string) => void;
  placeholder?: string;
}

export function QrScannerBox({ onScan, placeholder = 'Nhập hoặc quét mã QR (VD: NTU-QR-NTU-IT-2024-010)' }: QrScannerBoxProps) {
  const regionId = useId().replace(/:/g, '');
  const scannerRef = useRef<Html5Qrcode | null>(null);
  const [cameraOn, setCameraOn] = useState(false);
  const [camError, setCamError] = useState<string | null>(null);
  const [manualCode, setManualCode] = useState('');

  const stopCamera = async () => {
    if (scannerRef.current) {
      try {
        if (scannerRef.current.isScanning) {
          await scannerRef.current.stop();
        }
        scannerRef.current.clear();
      } catch {
        // ignore stop errors
      }
      scannerRef.current = null;
    }
    setCameraOn(false);
  };

  useEffect(() => {
    return () => {
      void stopCamera();
    };
  }, []);

  const startCamera = async () => {
    setCamError(null);
    try {
      setCameraOn(true);
      await new Promise((r) => setTimeout(r, 80));
      const qr = new Html5Qrcode(`qr-reader-${regionId}`);
      scannerRef.current = qr;
      await qr.start(
        { facingMode: 'environment' },
        { fps: 10, qrbox: { width: 220, height: 220 } },
        (decoded) => {
          onScan(decoded);
          void stopCamera();
        },
        () => {
          // ignore frame decode miss
        }
      );
    } catch {
      setCamError('Không thể mở Camera (cần quyền camera hoặc HTTPS trên mobile). Bạn có thể nhập tay mã QR bên dưới.');
      setCameraOn(false);
    }
  };

  return (
    <div className="space-y-2.5">
      <div className="flex flex-col sm:flex-row gap-2">
        <div className="relative flex-1">
          <QrCode className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
          <input
            value={manualCode}
            onChange={(e) => setManualCode(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && manualCode.trim()) {
                e.preventDefault();
                onScan(manualCode.trim());
                setManualCode('');
              }
            }}
            placeholder={placeholder}
            className="w-full pl-9 pr-3 py-2 text-sm font-mono border border-slate-300 rounded-lg bg-white"
          />
        </div>
        <button
          type="button"
          onClick={() => {
            if (manualCode.trim()) {
              onScan(manualCode.trim());
              setManualCode('');
            }
          }}
          className="px-3.5 py-2 text-sm font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer"
        >
          Xác nhận mã
        </button>
        <button
          type="button"
          onClick={() => (cameraOn ? void stopCamera() : void startCamera())}
          className={`px-3.5 py-2 text-sm font-semibold rounded-lg flex items-center justify-center gap-1.5 cursor-pointer ${
            cameraOn ? 'bg-rose-600 text-white' : 'bg-teal-600 text-white'
          }`}
        >
          {cameraOn ? <CameraOff className="w-4 h-4" /> : <Camera className="w-4 h-4" />}
          {cameraOn ? 'Tắt Camera' : 'Mở Camera QR'}
        </button>
      </div>

      {camError && <div className="text-xs text-amber-700 bg-amber-50 border border-amber-200 p-2 rounded-lg">{camError}</div>}

      {cameraOn && (
        <div className="rounded-xl overflow-hidden border border-slate-300 bg-slate-900 max-w-sm mx-auto">
          <div id={`qr-reader-${regionId}`} className="w-full" />
        </div>
      )}
    </div>
  );
}
