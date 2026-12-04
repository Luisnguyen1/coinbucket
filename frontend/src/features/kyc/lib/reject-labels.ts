/**
 * Human-readable text for Sumsub reject labels.
 * Keys match the provider's `rejectLabels` array (KYC-002-BE2).
 * Extend when new labels appear in the provider responses.
 */

export type RejectLabelKey =
  | 'DOCUMENT_PAGE_MISSING'
  | 'DOCUMENT_COUNTRY_UNSUPPORTED'
  | 'DOCUMENT_EXPIRED'
  | 'DOCUMENT_TEMPLATE_NOT_FOUND'
  | 'BAD_SELFIE'
  | 'SELFIE_DOCUMENT_MISMATCH'
  | 'EXPIRATION_DATE'
  | 'DOCUMENT_PHOTOGRAPHY'
  | 'DOCUMENT_UNREADABLE'
  | 'DOCUMENT_SCREENSHOT'
  | 'DOCUMENT_COLOUR_BLACK_AND_WHITE'
  | 'DOCUMENT_DAMAGED'
  | 'DOCUMENT_FORGERY'
  | 'POA_DOCUMENT_TYPE_UNSUPPORTED'
  | 'POA_DOCUMENT_OLD'
  | 'POA_ADDRESS_MISMATCH'
  | 'SOF_DOCUMENT_TYPE_UNSUPPORTED'
  | 'SOF_AMOUNT_INSUFFICIENT'
  | 'SOF_SOURCE_UNACCEPTABLE'

export const REJECT_LABEL_TEXT: Record<RejectLabelKey, string> = {
  DOCUMENT_PAGE_MISSING: 'Thiếu trang tài liệu',
  DOCUMENT_COUNTRY_UNSUPPORTED: 'Quốc gia tài liệu không được hỗ trợ',
  DOCUMENT_EXPIRED: 'Tài liệu đã hết hạn',
  DOCUMENT_TEMPLATE_NOT_FOUND: 'Không tìm thấy mẫu tài liệu',
  BAD_SELFIE: 'Ảnh chân dung không hợp lệ',
  SELFIE_DOCUMENT_MISMATCH: 'Chân dung không khớp với tài liệu',
  EXPIRATION_DATE: 'Ngày hết hạn',
  DOCUMENT_PHOTOGRAPHY: 'Chụp tài liệu không đạt yêu cầu',
  DOCUMENT_UNREADABLE: 'Tài liệu không đọc được',
  DOCUMENT_SCREENSHOT: 'Tài liệu là ảnh chụp màn hình',
  DOCUMENT_COLOUR_BLACK_AND_WHITE: 'Tài liệu đen trắng',
  DOCUMENT_DAMAGED: 'Tài liệu bị hư hỏng',
  DOCUMENT_FORGERY: 'Tài liệu bị làm giả',
  POA_DOCUMENT_TYPE_UNSUPPORTED: 'Loại giấy tờ chứng minh địa chỉ không hỗ trợ',
  POA_DOCUMENT_OLD: 'Giấy tờ chứng minh địa chỉ quá cũ',
  POA_ADDRESS_MISMATCH: 'Địa chỉ không khớp',
  SOF_DOCUMENT_TYPE_UNSUPPORTED: 'Loại giấy tờ nguồn tiền không hỗ trợ',
  SOF_AMOUNT_INSUFFICIENT: 'Số tiền nguồn tiền không đủ',
  SOF_SOURCE_UNACCEPTABLE: 'Nguồn tiền không được chấp nhận',
}

/** Fallback for unknown labels: format as "Label Name" with spaces. */
export function formatRejectLabel(label: string): string {
  return REJECT_LABEL_TEXT[label as RejectLabelKey] ?? label
    .toLowerCase()
    .replace(/_/g, ' ')
    .replace(/\b\w/g, (c) => c.toUpperCase())
}
