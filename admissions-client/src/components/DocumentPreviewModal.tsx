import { useEffect, useState } from 'react';
import { Download, FileText, X } from 'lucide-react';
import { apiClient } from '../lib/apiClient';
import { DocumentItem } from '../types/api';

export function DocumentPreviewModal({
  document,
  onClose,
}: {
  document: DocumentItem | null;
  onClose: () => void;
}) {
  const [objectUrl, setObjectUrl] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (!document) return;
    let active = true;
    let createdUrl: string | null = null;
    setLoading(true);
    setError(null);

    apiClient
      .getBlob(`/documents/${document.id}/file`)
      .then(({ blob }) => {
        if (!active) return;
        createdUrl = URL.createObjectURL(blob);
        setObjectUrl(createdUrl);
      })
      .catch((err: Error) => {
        if (!active) return;
        setError(err.message || 'Не удалось загрузить файл.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
      if (createdUrl) URL.revokeObjectURL(createdUrl);
      setObjectUrl(null);
    };
  }, [document?.id]);

  if (!document) return null;

  const isPdf = document.contentType.includes('pdf') || document.fileName.toLowerCase().endsWith('.pdf');

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
      <div className="flex max-h-[90vh] w-full max-w-4xl flex-col overflow-hidden rounded-xl border border-slate-200 bg-white shadow-xl">
        <div className="flex items-center justify-between border-b border-slate-200 px-5 py-3.5">
          <div className="flex items-center gap-2.5">
            <FileText className="h-5 w-5 text-blue-600" />
            <div>
              <h3 className="text-sm font-semibold text-slate-900">{document.fileName}</h3>
              <p className="text-xs text-slate-500">{document.contentType}</p>
            </div>
          </div>
          <div className="flex items-center gap-2">
            {objectUrl && (
              <a
                href={objectUrl}
                download={document.fileName}
                className="btn-secondary py-1.5 text-xs"
              >
                <Download className="h-3.5 w-3.5" />
                Скачать
              </a>
            )}
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
              aria-label="Закрыть"
            >
              <X className="h-5 w-5" />
            </button>
          </div>
        </div>

        <div className="flex-1 overflow-auto bg-slate-100 p-4">
          {loading && (
            <div className="flex h-64 items-center justify-center text-sm text-slate-500">
              Загрузка предпросмотра...
            </div>
          )}
          {error && (
            <div className="rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-700">
              {error}
            </div>
          )}
          {!loading && !error && objectUrl && (
            isPdf ? (
              <iframe
                src={objectUrl}
                title={document.fileName}
                className="h-[70vh] w-full rounded-lg border border-slate-200 bg-white"
              />
            ) : (
              <div className="flex justify-center">
                <img
                  src={objectUrl}
                  alt={document.fileName}
                  className="max-h-[72vh] rounded-lg border border-slate-200 bg-white object-contain shadow-sm"
                />
              </div>
            )
          )}
        </div>
      </div>
    </div>
  );
}
