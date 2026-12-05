import { backendHttp } from '../http';
import { downloadBlob, filenameFromContentDisposition } from '../../shared/utils/download';

export async function downloadApiFile(
  path: string,
  fallbackFilename: string,
  params?: Record<string, string | undefined>,
): Promise<void> {
  const response = await backendHttp.get<Blob>(path, {
    params,
    responseType: 'blob',
  });
  downloadBlob(
    response.data,
    filenameFromContentDisposition(response.headers['content-disposition'], fallbackFilename),
  );
}
