#!/usr/bin/env node
/**
 * 狂野术士卡牌设计表 轻量化增量对比脚本 (Zero-dependency Node.js)
 *
 * 用法:
 *   node WildSorcererMod/tools/design_diff.mjs                 # 对比当前 xlsx 与上次基线快照，仅输出变更行与待处理行
 *   node WildSorcererMod/tools/design_diff.mjs sync            # 将已实装行的 Excel 状态归档为 已实装/已删除，并同步基线快照
 *   node WildSorcererMod/tools/design_diff.mjs archive-synced  # 仅将与快照一致的已实装行归档为 已实装/已删除（不影响未实装新改动）
 *   node WildSorcererMod/tools/design_diff.mjs --save          # 输出对比结果后，将当前表格保存为新基线快照
 *   node WildSorcererMod/tools/design_diff.mjs --pending       # 仅列出「状态」列非 已实装/已删除 的待处理行
 *   node WildSorcererMod/tools/design_diff.mjs --query 关键词  # 按卡名/类名精确查询单行，免读整表
 *   node WildSorcererMod/tools/design_diff.mjs --json          # 以 JSON 格式输出对比结果
 */

import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const DEFAULT_XLSX = path.resolve(__dirname, '..', '狂野术士卡牌设计表.xlsx');
const DEFAULT_SNAPSHOT = path.resolve(__dirname, '.design_table_snapshot.json');

// 忽略非数据类的统计/说明页签
const IGNORED_SHEETS = new Set(['卡池统计与填写说明']);
// 判断模板空行时忽略的默认预填列（如预填的序号、固定类型「攻击/技能/能力」、默认权重「1」）
const TEMPLATE_DEFAULT_COLS = new Set(['序号', '类型', '权重']);
// 已完结状态集合（其余状态如 待新增/待修改/待删除/空 均视为待处理）
const DONE_STATUSES = new Set(['已实装', '已删除']);

// ==================== 极简 ZIP + XLSX 解析器 ====================

function readZipEntries(buffer) {
  // 从文件末尾反向查找 End of Central Directory (0x06054b50)
  let eocdOffset = -1;
  const minOffset = Math.max(0, buffer.length - 65557);
  for (let i = buffer.length - 22; i >= minOffset; i--) {
    if (buffer.readUInt32LE(i) === 0x06054b50) {
      eocdOffset = i;
      break;
    }
  }
  if (eocdOffset < 0) {
    throw new Error('无效的 .xlsx (ZIP) 文件：未找到中央目录结束标记');
  }

  const totalEntries = buffer.readUInt16LE(eocdOffset + 10);
  const cdOffset = buffer.readUInt32LE(eocdOffset + 16);

  const entries = new Map();
  let ptr = cdOffset;
  for (let i = 0; i < totalEntries; i++) {
    if (buffer.readUInt32LE(ptr) !== 0x02014b50) {
      throw new Error('ZIP 中央目录损坏');
    }
    const compressionMethod = buffer.readUInt16LE(ptr + 10);
    const compressedSize = buffer.readUInt32LE(ptr + 20);
    const fileNameLen = buffer.readUInt16LE(ptr + 28);
    const extraLen = buffer.readUInt16LE(ptr + 30);
    const commentLen = buffer.readUInt16LE(ptr + 32);
    const localHeaderOffset = buffer.readUInt32LE(ptr + 42);

    const fileName = buffer.subarray(ptr + 46, ptr + 46 + fileNameLen).toString('utf8');
    ptr += 46 + fileNameLen + extraLen + commentLen;

    entries.set(fileName, () => {
      if (buffer.readUInt32LE(localHeaderOffset) !== 0x04034b50) {
        throw new Error(`ZIP 本地文件头损坏: ${fileName}`);
      }
      const localNameLen = buffer.readUInt16LE(localHeaderOffset + 26);
      const localExtraLen = buffer.readUInt16LE(localHeaderOffset + 28);
      const dataStart = localHeaderOffset + 30 + localNameLen + localExtraLen;
      const raw = buffer.subarray(dataStart, dataStart + compressedSize);
      if (compressionMethod === 0) return raw;
      if (compressionMethod === 8) return zlib.inflateRawSync(raw);
      throw new Error(`不支持的 ZIP 压缩算法 (${compressionMethod}): ${fileName}`);
    });
  }
  return entries;
}

function decodeXmlText(str) {
  if (!str) return '';
  return str
    .replace(/_x000D_\n?/gi, '\n')
    .replace(/\r\n|\r/g, '\n')
    .replace(/&#x([0-9a-fA-F]+);/g, (_, hex) => String.fromCodePoint(parseInt(hex, 16)))
    .replace(/&#(\d+);/g, (_, dec) => String.fromCodePoint(parseInt(dec, 10)))
    .replace(/&quot;/g, '"')
    .replace(/&apos;/g, "'")
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&amp;/g, '&');
}

function extractTextNodes(xmlFragment) {
  const parts = [];
  const tRegex = /<t\b(?:(?:"[^"]*"|'[^']*'|[^/>])*)(?:\/>|>([\s\S]*?)<\/t>)/g;
  let m;
  while ((m = tRegex.exec(xmlFragment)) !== null) {
    if (m[1] !== undefined) {
      parts.push(decodeXmlText(m[1]));
    }
  }
  return parts.join('');
}

function parseSharedStrings(xml) {
  const strings = [];
  const siRegex = /<si\b(?:(?:"[^"]*"|'[^']*'|[^/>])*)(?:\/>|>([\s\S]*?)<\/si>)/g;
  let m;
  while ((m = siRegex.exec(xml)) !== null) {
    strings.push(m[1] !== undefined ? extractTextNodes(m[1]) : '');
  }
  return strings;
}

function parseAttributes(attrStr) {
  const attrs = {};
  const attrRegex = /([a-zA-Z0-9_:-]+)\s*=\s*"([^"]*)"/g;
  let m;
  while ((m = attrRegex.exec(attrStr)) !== null) {
    attrs[m[1]] = decodeXmlText(m[2]);
  }
  return attrs;
}

function colLettersToIndex(cellRef) {
  const match = /^([A-Z]+)/i.exec(cellRef);
  if (!match) return 0;
  const letters = match[1].toUpperCase();
  let idx = 0;
  for (let i = 0; i < letters.length; i++) {
    idx = idx * 26 + (letters.charCodeAt(i) - 64);
  }
  return idx - 1; // 0-based
}

function indexToColLetters(colIdx) {
  let n = colIdx + 1;
  let letters = '';
  while (n > 0) {
    const rem = (n - 1) % 26;
    letters = String.fromCharCode(65 + rem) + letters;
    n = Math.floor((n - 1) / 26);
  }
  return letters;
}

function escapeXmlText(str) {
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function writeZipWithReplacements(origBuf, replacementsMap) {
  let eocdOffset = -1;
  const minOffset = Math.max(0, origBuf.length - 65557);
  for (let i = origBuf.length - 22; i >= minOffset; i--) {
    if (origBuf.readUInt32LE(i) === 0x06054b50) {
      eocdOffset = i;
      break;
    }
  }
  if (eocdOffset < 0) throw new Error('无效的 .xlsx (ZIP) 文件：未找到 EOCD');

  const totalEntries = origBuf.readUInt16LE(eocdOffset + 10);
  const cdOffset = origBuf.readUInt32LE(eocdOffset + 16);

  const localChunks = [];
  const cdChunks = [];
  let currentLocalOffset = 0;
  let ptr = cdOffset;

  for (let i = 0; i < totalEntries; i++) {
    if (origBuf.readUInt32LE(ptr) !== 0x02014b50) throw new Error('ZIP 中央目录损坏');
    const verMade = origBuf.readUInt16LE(ptr + 4);
    const verNeed = origBuf.readUInt16LE(ptr + 6);
    const origFlag = origBuf.readUInt16LE(ptr + 8);
    const origMethod = origBuf.readUInt16LE(ptr + 10);
    const dosTime = origBuf.readUInt16LE(ptr + 12);
    const dosDate = origBuf.readUInt16LE(ptr + 14);
    const origCrc = origBuf.readUInt32LE(ptr + 16);
    const origCompSize = origBuf.readUInt32LE(ptr + 20);
    const origUncompSize = origBuf.readUInt32LE(ptr + 24);
    const fileNameLen = origBuf.readUInt16LE(ptr + 28);
    const cdExtraLen = origBuf.readUInt16LE(ptr + 30);
    const cdCommentLen = origBuf.readUInt16LE(ptr + 32);
    const internalAttr = origBuf.readUInt16LE(ptr + 36);
    const externalAttr = origBuf.readUInt32LE(ptr + 38);
    const origLocalOffset = origBuf.readUInt32LE(ptr + 42);

    const fileNameBuf = origBuf.subarray(ptr + 46, ptr + 46 + fileNameLen);
    const fileName = fileNameBuf.toString('utf8');
    const cdExtraBuf = origBuf.subarray(ptr + 46 + fileNameLen, ptr + 46 + fileNameLen + cdExtraLen);
    const cdCommentBuf = origBuf.subarray(
      ptr + 46 + fileNameLen + cdExtraLen,
      ptr + 46 + fileNameLen + cdExtraLen + cdCommentLen
    );
    ptr += 46 + fileNameLen + cdExtraLen + cdCommentLen;

    let flag = origFlag;
    let method = origMethod;
    let crc = origCrc;
    let compPayload;
    let uncompSize = origUncompSize;
    let localExtraBuf = Buffer.alloc(0);

    if (replacementsMap.has(fileName)) {
      const uncompBuf = replacementsMap.get(fileName);
      flag = 0;
      method = 8;
      crc = zlib.crc32(uncompBuf) >>> 0;
      compPayload = zlib.deflateRawSync(uncompBuf);
      uncompSize = uncompBuf.length;
    } else {
      const localNameLen = origBuf.readUInt16LE(origLocalOffset + 26);
      const localExtraLen = origBuf.readUInt16LE(origLocalOffset + 28);
      localExtraBuf = origBuf.subarray(origLocalOffset + 30 + localNameLen, origLocalOffset + 30 + localNameLen + localExtraLen);
      const dataStart = origLocalOffset + 30 + localNameLen + localExtraLen;
      compPayload = origBuf.subarray(dataStart, dataStart + origCompSize);
    }

    const lfh = Buffer.alloc(30);
    lfh.writeUInt32LE(0x04034b50, 0);
    lfh.writeUInt16LE(verNeed, 4);
    lfh.writeUInt16LE(flag, 6);
    lfh.writeUInt16LE(method, 8);
    lfh.writeUInt16LE(dosTime, 10);
    lfh.writeUInt16LE(dosDate, 12);
    lfh.writeUInt32LE(crc, 14);
    lfh.writeUInt32LE(compPayload.length, 18);
    lfh.writeUInt32LE(uncompSize, 22);
    lfh.writeUInt16LE(fileNameBuf.length, 26);
    lfh.writeUInt16LE(localExtraBuf.length, 28);

    const newLocalOffset = currentLocalOffset;
    localChunks.push(lfh, fileNameBuf, localExtraBuf, compPayload);
    currentLocalOffset += lfh.length + fileNameBuf.length + localExtraBuf.length + compPayload.length;

    const cdh = Buffer.alloc(46);
    cdh.writeUInt32LE(0x02014b50, 0);
    cdh.writeUInt16LE(verMade, 4);
    cdh.writeUInt16LE(verNeed, 6);
    cdh.writeUInt16LE(flag, 8);
    cdh.writeUInt16LE(method, 10);
    cdh.writeUInt16LE(dosTime, 12);
    cdh.writeUInt16LE(dosDate, 14);
    cdh.writeUInt32LE(crc, 16);
    cdh.writeUInt32LE(compPayload.length, 20);
    cdh.writeUInt32LE(uncompSize, 24);
    cdh.writeUInt16LE(fileNameBuf.length, 28);
    cdh.writeUInt16LE(cdExtraBuf.length, 30);
    cdh.writeUInt16LE(cdCommentBuf.length, 32);
    cdh.writeUInt16LE(0, 34);
    cdh.writeUInt16LE(internalAttr, 36);
    cdh.writeUInt32LE(externalAttr, 38);
    cdh.writeUInt32LE(newLocalOffset, 42);

    cdChunks.push(cdh, fileNameBuf, cdExtraBuf, cdCommentBuf);
  }

  const cdBuf = Buffer.concat(cdChunks);
  const eocd = Buffer.alloc(22);
  eocd.writeUInt32LE(0x06054b50, 0);
  eocd.writeUInt16LE(0, 4);
  eocd.writeUInt16LE(0, 6);
  eocd.writeUInt16LE(totalEntries, 8);
  eocd.writeUInt16LE(totalEntries, 10);
  eocd.writeUInt32LE(cdBuf.length, 12);
  eocd.writeUInt32LE(currentLocalOffset, 16);
  eocd.writeUInt16LE(0, 20);

  return Buffer.concat([...localChunks, cdBuf, eocd]);
}

function hasConcreteEffect(fields) {
  const effectText =
    fields['基础效果描述'] ||
    fields['效果文本(弹窗显示)'] ||
    fields['卡面效果描述'] ||
    '';
  return effectText.trim() !== '';
}

function getArchivedStatusForRow(fields) {
  const st = (fields['状态'] || '').trim();
  if (DONE_STATUSES.has(st)) return null;
  if (st === '待删除') return '已删除';
  if ((st === '待修改' || st === '待新增') && hasConcreteEffect(fields)) {
    return '已实装';
  }
  return null;
}

function updateRowCellSharedStringInSheetXml(wsXml, rowNum, colIdx, ssIndex) {
  const cellRef = `${indexToColLetters(colIdx)}${rowNum}`;
  const rowRegex = /<row\b((?:"[^"]*"|'[^']*'|[^/>])*)(?:\/>|>([\s\S]*?)<\/row>)/g;
  return wsXml.replace(rowRegex, (fullRow, rowAttrsStr, rowBody) => {
    const rowAttrs = parseAttributes(rowAttrsStr);
    if (parseInt(rowAttrs.r || '0', 10) !== rowNum || rowBody === undefined) {
      return fullRow;
    }

    const cellRegex = /<c\b((?:"[^"]*"|'[^']*'|[^/>])*)(?:\/>|>([\s\S]*?)<\/c>)/g;
    let found = false;
    let updatedBody = rowBody.replace(cellRegex, (fullCell, cellAttrsStr) => {
      const cAttrs = parseAttributes(cellAttrsStr);
      if (cAttrs.r !== cellRef) return fullCell;
      found = true;
      const styleAttr = cAttrs.s !== undefined ? ` s="${cAttrs.s}"` : '';
      return `<c r="${cellRef}"${styleAttr} t="s"><v>${ssIndex}</v></c>`;
    });

    if (!found) {
      const newCellXml = `<c r="${cellRef}" t="s"><v>${ssIndex}</v></c>`;
      let inserted = false;
      updatedBody = updatedBody.replace(cellRegex, (fullCell, cellAttrsStr) => {
        if (inserted) return fullCell;
        const cAttrs = parseAttributes(cellAttrsStr);
        if (cAttrs.r && colLettersToIndex(cAttrs.r) > colIdx) {
          inserted = true;
          return `${newCellXml}${fullCell}`;
        }
        return fullCell;
      });
      if (!inserted) {
        updatedBody += newCellXml;
      }
    }

    return `<row${rowAttrsStr}>${updatedBody}</row>`;
  });
}

/**
 * 将指定待归档行的「状态」列回写至 .xlsx 文件（待新增/待修改 -> 已实装，待删除 -> 已删除）
 * @param {string} xlsxPath
 * @param {Map<string, Map<number, string>>} updatesBySheet  sheetName -> Map(excelRow -> targetStatus)
 */
function writeStatusUpdatesToXlsx(xlsxPath, updatesBySheet) {
  let totalTargetCount = 0;
  for (const m of updatesBySheet.values()) totalTargetCount += m.size;
  if (totalTargetCount === 0) return 0;

  const origBuf = fs.readFileSync(xlsxPath);
  const entries = readZipEntries(origBuf);

  let ssXml = entries.has('xl/sharedStrings.xml')
    ? entries.get('xl/sharedStrings.xml')().toString('utf8')
    : '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" count="0" uniqueCount="0"></sst>';
  const sharedStrings = parseSharedStrings(ssXml);
  let ssModified = false;

  const ensureSharedString = (text) => {
    let idx = sharedStrings.indexOf(text);
    if (idx >= 0) return idx;
    idx = sharedStrings.length;
    sharedStrings.push(text);
    ssXml = ssXml.replace(/<\/sst>\s*$/, `<si><t>${escapeXmlText(text)}</t></si></sst>`);
    ssXml = ssXml.replace(/uniqueCount="(\d+)"/, (_, n) => `uniqueCount="${parseInt(n, 10) + 1}"`);
    ssModified = true;
    return idx;
  };

  const wbXml = entries.get('xl/workbook.xml')().toString('utf8');
  const relsXml = entries.get('xl/_rels/workbook.xml.rels')().toString('utf8');

  const relMap = new Map();
  const relRegex = /<Relationship\b([^>]*)\/?>/g;
  let m;
  while ((m = relRegex.exec(relsXml)) !== null) {
    const attrs = parseAttributes(m[1]);
    if (attrs.Id && attrs.Target) {
      const cleanTarget = attrs.Target.startsWith('xl/')
        ? attrs.Target
        : `xl/${attrs.Target.replace(/^\/+/, '')}`;
      relMap.set(attrs.Id, cleanTarget);
    }
  }

  const replacements = new Map();
  let appliedCount = 0;

  const sheetRegex = /<sheet\b([^>]*)\/?>/g;
  while ((m = sheetRegex.exec(wbXml)) !== null) {
    const attrs = parseAttributes(m[1]);
    const sheetName = attrs.name;
    const rId = attrs['r:id'] || attrs.id;
    const target = relMap.get(rId);
    if (!sheetName || !target || !entries.has(target)) continue;
    const rowUpdates = updatesBySheet.get(sheetName);
    if (!rowUpdates || rowUpdates.size === 0) continue;

    let wsXml = entries.get(target)().toString('utf8');
    const rawRows = parseWorksheetRows(wsXml, sharedStrings);
    if (rawRows.length === 0) continue;

    let statusColIdx = -1;
    for (const [colIdx, val] of rawRows[0].cells.entries()) {
      if (val === '状态') {
        statusColIdx = colIdx;
        break;
      }
    }
    if (statusColIdx < 0) continue;

    for (const [excelRow, newStatus] of rowUpdates.entries()) {
      const ssIdx = ensureSharedString(newStatus);
      wsXml = updateRowCellSharedStringInSheetXml(wsXml, excelRow, statusColIdx, ssIdx);
      appliedCount++;
    }

    replacements.set(target, Buffer.from(wsXml, 'utf8'));
  }

  if (ssModified) {
    replacements.set('xl/sharedStrings.xml', Buffer.from(ssXml, 'utf8'));
  }

  if (appliedCount > 0) {
    const newZipBuf = writeZipWithReplacements(origBuf, replacements);
    fs.writeFileSync(xlsxPath, newZipBuf);
  }

  return appliedCount;
}

function parseWorksheetRows(xml, sharedStrings) {
  const parsedRows = [];
  const rowRegex = /<row\b((?:"[^"]*"|'[^']*'|[^/>])*)(?:\/>|>([\s\S]*?)<\/row>)/g;
  let rm;
  while ((rm = rowRegex.exec(xml)) !== null) {
    if (rm[2] === undefined) continue;
    const rowAttrs = parseAttributes(rm[1]);
    const rowNum = parseInt(rowAttrs.r || '0', 10);
    const cells = new Map();

    const cellRegex = /<c\b((?:"[^"]*"|'[^']*'|[^/>])*)(?:\/>|>([\s\S]*?)<\/c>)/g;
    let cm;
    while ((cm = cellRegex.exec(rm[2])) !== null) {
      const cAttrs = parseAttributes(cm[1]);
      const body = cm[2] || '';
      if (!cAttrs.r) continue;
      const colIdx = colLettersToIndex(cAttrs.r);
      let val = '';

      if (cAttrs.t === 's') {
        const vMatch = /<v(?:\s[^>]*)?>([\s\S]*?)<\/v>/.exec(body);
        if (vMatch) {
          const sIdx = parseInt(vMatch[1].trim(), 10);
          val = sharedStrings[sIdx] ?? '';
        }
      } else if (cAttrs.t === 'inlineStr') {
        val = extractTextNodes(body);
      } else if (cAttrs.t === 'b') {
        const vMatch = /<v(?:\s[^>]*)?>([\s\S]*?)<\/v>/.exec(body);
        val = vMatch && vMatch[1].trim() === '1' ? 'TRUE' : 'FALSE';
      } else {
        const vMatch = /<v(?:\s[^>]*)?>([\s\S]*?)<\/v>/.exec(body);
        if (vMatch) {
          val = decodeXmlText(vMatch[1].trim());
        }
      }

      val = val.replace(/\r\n|\r/g, '\n').trim();
      if (val !== '') {
        cells.set(colIdx, val);
      }
    }
    parsedRows.push({ rowNum, cells });
  }
  return parsedRows;
}

function parseWorkbook(xlsxPath) {
  const buf = fs.readFileSync(xlsxPath);
  const sha256 = crypto.createHash('sha256').update(buf).digest('hex');
  const entries = readZipEntries(buf);

  const sharedStrings = entries.has('xl/sharedStrings.xml')
    ? parseSharedStrings(entries.get('xl/sharedStrings.xml')().toString('utf8'))
    : [];

  const wbXml = entries.get('xl/workbook.xml')().toString('utf8');
  const relsXml = entries.get('xl/_rels/workbook.xml.rels')().toString('utf8');

  const relMap = new Map();
  const relRegex = /<Relationship\b([^>]*)\/?>/g;
  let m;
  while ((m = relRegex.exec(relsXml)) !== null) {
    const attrs = parseAttributes(m[1]);
    if (attrs.Id && attrs.Target) {
      const cleanTarget = attrs.Target.startsWith('xl/')
        ? attrs.Target
        : `xl/${attrs.Target.replace(/^\/+/, '')}`;
      relMap.set(attrs.Id, cleanTarget);
    }
  }

  const sheets = [];
  const sheetRegex = /<sheet\b([^>]*)\/?>/g;
  while ((m = sheetRegex.exec(wbXml)) !== null) {
    const attrs = parseAttributes(m[1]);
    const sheetName = attrs.name;
    const rId = attrs['r:id'] || attrs.id;
    const target = relMap.get(rId);
    if (!sheetName || !target || !entries.has(target)) continue;
    if (IGNORED_SHEETS.has(sheetName)) continue;

    const wsXml = entries.get(target)().toString('utf8');
    const rawRows = parseWorksheetRows(wsXml, sharedStrings);
    if (rawRows.length === 0) continue;

    // 第一行作为表头
    const headerRow = rawRows[0];
    const maxCol = Math.max(...headerRow.cells.keys(), -1);
    if (maxCol < 0) continue;

    const headers = [];
    for (let c = 0; c <= maxCol; c++) {
      headers.push(headerRow.cells.get(c) || `Col_${c + 1}`);
    }
    // 仅处理带「序号」或「状态」的数据页签
    if (!headers.includes('序号') && !headers.includes('状态')) continue;

    const rows = [];
    for (let i = 1; i < rawRows.length; i++) {
      const r = rawRows[i];
      const fields = {};
      let hasMeaningfulContent = false;

      for (let c = 0; c < headers.length; c++) {
        const colName = headers[c];
        const v = r.cells.get(c) || '';
        fields[colName] = v;
        if (v !== '' && !TEMPLATE_DEFAULT_COLS.has(colName)) {
          hasMeaningfulContent = true;
        }
      }

      if (!hasMeaningfulContent) continue; // 跳过底部预填模板空行

      rows.push({
        excelRow: r.rowNum,
        fields,
      });
    }

    sheets.push({
      name: sheetName,
      headers,
      rows,
    });
  }

  return { sha256, sheets };
}

// ==================== 行身份匹配与字段级 Diff ====================

const IDENTITY_CANDIDATE_COLS = [
  ['卡牌名称(中)', '英文名/类名(可选)'],
  ['遗物名称(中)', '英文名/类名'],
  ['效果ID(英文)', '效果名称(中)'],
  ['模块ID(英文)', '模块名称(中)'],
];

function getIdentityToken(fields) {
  for (const pair of IDENTITY_CANDIDATE_COLS) {
    const vals = pair.map((col) => (fields[col] || '').trim()).filter(Boolean);
    if (vals.length > 0) return vals.join(' | ');
  }
  return '';
}

function formatRowLabel(fields, excelRow) {
  const id = fields['序号'] ? `#${fields['序号']}` : `R${excelRow}`;
  const zh =
    fields['卡牌名称(中)'] ||
    fields['遗物名称(中)'] ||
    fields['效果名称(中)'] ||
    fields['模块名称(中)'] ||
    '';
  const en =
    fields['英文名/类名(可选)'] ||
    fields['英文名/类名'] ||
    fields['效果ID(英文)'] ||
    fields['模块ID(英文)'] ||
    '';
  const namePart = [zh, en ? `(${en})` : ''].filter(Boolean).join(' ');
  return `[Row ${excelRow} | ${id}] ${namePart || '(未命名)'}`.trim();
}

function diffSheet(oldSheet, newSheet) {
  const oldRows = oldSheet ? oldSheet.rows : [];
  const newRows = newSheet ? newSheet.rows : [];
  const headers = newSheet ? newSheet.headers : oldSheet.headers;

  const matchedOld = new Set();
  const matchedNew = new Set();
  const pairs = [];

  // Pass 1: (序号 + 名称/ID) 完全一致（区分同表内已删除旧同名卡与新同名卡）
  const oldBySeqAndId = new Map();
  oldRows.forEach((r, idx) => {
    const seq = r.fields['序号'] || '';
    const idTok = getIdentityToken(r.fields);
    if (idTok) {
      const key = `${seq}@@${idTok}`;
      if (!oldBySeqAndId.has(key)) oldBySeqAndId.set(key, []);
      oldBySeqAndId.get(key).push(idx);
    }
  });

  newRows.forEach((nr, nIdx) => {
    const seq = nr.fields['序号'] || '';
    const idTok = getIdentityToken(nr.fields);
    if (!idTok) return;
    const key = `${seq}@@${idTok}`;
    const candidates = oldBySeqAndId.get(key);
    if (candidates && candidates.length > 0) {
      const oIdx = candidates.shift();
      matchedOld.add(oIdx);
      matchedNew.add(nIdx);
      pairs.push([oldRows[oIdx], nr]);
    }
  });

  // Pass 2: 名称/ID 一致但序号发生位移（例如在中间插入或删除了整行）
  const oldByIdOnly = new Map();
  oldRows.forEach((r, idx) => {
    if (matchedOld.has(idx)) return;
    const idTok = getIdentityToken(r.fields);
    if (idTok) {
      if (!oldByIdOnly.has(idTok)) oldByIdOnly.set(idTok, []);
      oldByIdOnly.get(idTok).push(idx);
    }
  });

  newRows.forEach((nr, nIdx) => {
    if (matchedNew.has(nIdx)) return;
    const idTok = getIdentityToken(nr.fields);
    if (!idTok) return;
    const candidates = oldByIdOnly.get(idTok);
    if (candidates && candidates.length > 0) {
      const oIdx = candidates.shift();
      matchedOld.add(oIdx);
      matchedNew.add(nIdx);
      pairs.push([oldRows[oIdx], nr]);
    }
  });

  // Pass 3: 序号一致（原位改名/替换卡牌）
  const oldBySeqOnly = new Map();
  oldRows.forEach((r, idx) => {
    if (matchedOld.has(idx)) return;
    const seq = r.fields['序号'] || '';
    if (seq) {
      if (!oldBySeqOnly.has(seq)) oldBySeqOnly.set(seq, []);
      oldBySeqOnly.get(seq).push(idx);
    }
  });

  newRows.forEach((nr, nIdx) => {
    if (matchedNew.has(nIdx)) return;
    const seq = nr.fields['序号'] || '';
    if (!seq) return;
    const candidates = oldBySeqOnly.get(seq);
    if (candidates && candidates.length === 1) {
      const oIdx = candidates.shift();
      matchedOld.add(oIdx);
      matchedNew.add(nIdx);
      pairs.push([oldRows[oIdx], nr]);
    }
  });

  const added = [];
  newRows.forEach((nr, nIdx) => {
    if (!matchedNew.has(nIdx)) added.push(nr);
  });

  const removed = [];
  oldRows.forEach((or, oIdx) => {
    if (!matchedOld.has(oIdx)) removed.push(or);
  });

  const modified = [];
  for (const [or, nr] of pairs) {
    const allCols = Array.from(new Set([...headers, ...Object.keys(or.fields), ...Object.keys(nr.fields)]));
    const changes = [];
    for (const col of allCols) {
      const ov = or.fields[col] ?? '';
      const nv = nr.fields[col] ?? '';
      if (ov !== nv) {
        changes.push({ column: col, from: ov, to: nv });
      }
    }
    if (changes.length > 0) {
      // 若仅将「状态」列归档为 已实装/已删除（其余设计字段未变），不视为需要改代码的变更行
      const isArchiveStatusOnly =
        changes.length === 1 &&
        changes[0].column === '状态' &&
        DONE_STATUSES.has((changes[0].to || '').trim());
      if (!isArchiveStatusOnly) {
        modified.push({
          excelRow: nr.excelRow,
          oldExcelRow: or.excelRow,
          fields: nr.fields,
          changes,
        });
      }
    }
  }

  // 待处理状态行（「状态」不是 已实装 且不是 已删除，例如 待新增/待修改/待删除 或漏填状态的新行）
  const pending = newRows.filter((nr) => {
    const st = (nr.fields['状态'] || '').trim();
    return !DONE_STATUSES.has(st);
  });

  return {
    sheet: (newSheet || oldSheet).name,
    headers,
    added,
    modified,
    removed,
    pending,
  };
}

// ==================== 输出格式化 ====================

function formatCompactFields(fields, headers) {
  const parts = [];
  for (const h of headers) {
    const v = fields[h];
    if (v !== undefined && v !== '') {
      parts.push(`${h}: ${v.replace(/\n/g, ' ⏎ ')}`);
    }
  }
  return parts.join(' | ');
}

function printHumanReport(report, options) {
  const { isFirstSnapshot, snapshotSaved, xlsxPath, pendingOnly } = options;

  if (isFirstSnapshot && !pendingOnly) {
    console.log('ℹ️ 尚未找到历史基线快照。');
    if (snapshotSaved) {
      console.log(`✅ 已根据当前设计表初始化基线快照（共 ${report.totalRows} 行有效数据）。`);
    } else {
      console.log('💡 请运行 `node WildSorcererMod/tools/design_diff.mjs sync` 初始化基线快照。');
    }
  }

  let hasAnyDiff = false;
  let hasAnyPending = false;

  for (const s of report.sheets) {
    const showDiff = !pendingOnly && !isFirstSnapshot && (s.added.length > 0 || s.modified.length > 0 || s.removed.length > 0);
    // 默认 diff 模式以快照增量为准（用户无需手动把 Excel 状态改回「已实装」也不会重复刷屏）；仅在 --pending 或首次无快照时列出状态列待处理项
    const extraPending = pendingOnly || isFirstSnapshot ? s.pending : [];

    if (!showDiff && extraPending.length === 0) continue;

    console.log(`\n==================== 【${s.sheet}】 ====================`);

    if (showDiff) {
      hasAnyDiff = true;

      for (const r of s.added) {
        console.log(`➕ [新增行] ${formatRowLabel(r.fields, r.excelRow)}`);
        console.log(`   ${formatCompactFields(r.fields, s.headers)}`);
      }

      for (const m of s.modified) {
        console.log(`✏️ [修改行] ${formatRowLabel(m.fields, m.excelRow)}`);
        for (const c of m.changes) {
          const fromStr = (c.from || '(空)').replace(/\n/g, ' ⏎ ');
          const toStr = (c.to || '(空)').replace(/\n/g, ' ⏎ ');
          console.log(`   Δ ${c.column}: "${fromStr}"  -->  "${toStr}"`);
        }
        console.log(`   [当前完整行] ${formatCompactFields(m.fields, s.headers)}`);
      }

      for (const r of s.removed) {
        console.log(`➖ [删除行] ${formatRowLabel(r.fields, r.excelRow)}`);
        console.log(`   ${formatCompactFields(r.fields, s.headers)}`);
      }
    }

    if (extraPending.length > 0) {
      hasAnyPending = true;
      for (const r of extraPending) {
        const st = r.fields['状态'] || '(未填状态)';
        console.log(`📌 [待处理状态: ${st}] ${formatRowLabel(r.fields, r.excelRow)}`);
        console.log(`   ${formatCompactFields(r.fields, s.headers)}`);
      }
    }
  }

  if (!isFirstSnapshot && !pendingOnly && !hasAnyDiff && !hasAnyPending) {
    console.log(`✅ 无任何变更行，且无待处理状态行（数据源: ${path.basename(xlsxPath)}）。`);
  } else if (pendingOnly && !hasAnyPending) {
    console.log('✅ 当前所有有效行的状态均为「已实装」或「已删除」，无待处理项。');
  }

  if (snapshotSaved && !isFirstSnapshot) {
    console.log('\n💾 基线快照已同步为最新设计表状态。');
  }
}

// ==================== CLI 入口 ====================

function parseArgs(argv) {
  const opts = {
    xlsx: DEFAULT_XLSX,
    snapshot: DEFAULT_SNAPSHOT,
    save: false,
    syncOnly: false,
    archiveSyncedOnly: false,
    noXlsxStatus: false,
    pendingOnly: false,
    json: false,
    sheetFilter: null,
    query: null,
  };

  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === 'sync' || arg === '--sync') {
      opts.save = true;
      opts.syncOnly = true;
    } else if (arg === 'archive-synced' || arg === '--archive-synced') {
      opts.archiveSyncedOnly = true;
    } else if (arg === '--no-xlsx-status') {
      opts.noXlsxStatus = true;
    } else if (arg === '--save' || arg === '-s' || arg === '--update') {
      opts.save = true;
    } else if (arg === '--pending' || arg === '-p') {
      opts.pendingOnly = true;
    } else if (arg === '--json' || arg === '-j') {
      opts.json = true;
    } else if (arg === '--xlsx' && argv[i + 1]) {
      opts.xlsx = path.resolve(argv[++i]);
    } else if (arg === '--snapshot' && argv[i + 1]) {
      opts.snapshot = path.resolve(argv[++i]);
    } else if (arg === '--sheet' && argv[i + 1]) {
      opts.sheetFilter = argv[++i];
    } else if ((arg === '--query' || arg === '-q') && argv[i + 1]) {
      opts.query = argv[++i];
    } else if (arg === '--help' || arg === '-h') {
      console.log(
        [
          '狂野术士卡牌设计表 增量对比工具',
          '',
          '用法:',
          '  node WildSorcererMod/tools/design_diff.mjs                 查看相较上次快照的新增/修改/删除行及待处理状态行',
          '  node WildSorcererMod/tools/design_diff.mjs sync            将已填写具体效果的待处理行状态回写为「已实装/已删除」，并更新基线快照',
          '  node WildSorcererMod/tools/design_diff.mjs archive-synced  仅回写已与快照一致的往期实装行状态（保留尚未实装的新改动）',
          '  node WildSorcererMod/tools/design_diff.mjs --save          输出 diff 并同步更新基线快照',
          '  node WildSorcererMod/tools/design_diff.mjs --pending       仅列出状态非「已实装/已删除」的行',
          '  node WildSorcererMod/tools/design_diff.mjs --query 词      按名称/类名/ID搜索单行内容',
          '  node WildSorcererMod/tools/design_diff.mjs --sheet 页签    仅检查指定页签',
          '  node WildSorcererMod/tools/design_diff.mjs --json          输出结构化 JSON',
        ].join('\n')
      );
      process.exit(0);
    }
  }
  return opts;
}

function saveSnapshotFile(snapshotPath, workbook, xlsxPath) {
  const payload = {
    updatedAt: new Date().toISOString(),
    sourceFile: path.basename(xlsxPath),
    sha256: workbook.sha256,
    sheets: workbook.sheets,
  };
  fs.mkdirSync(path.dirname(snapshotPath), { recursive: true });
  fs.writeFileSync(snapshotPath, JSON.stringify(payload, null, 2), 'utf8');
}

function main() {
  const opts = parseArgs(process.argv.slice(2));

  if (!fs.existsSync(opts.xlsx)) {
    console.error(`❌ 找不到设计表文件: ${opts.xlsx}`);
    process.exit(1);
  }

  let currentWb = parseWorkbook(opts.xlsx);
  let totalRows = currentWb.sheets.reduce((acc, s) => acc + s.rows.length, 0);

  // 单卡/词条按需查询模式
  if (opts.query) {
    const kw = opts.query.toLowerCase();
    const hits = [];
    for (const s of currentWb.sheets) {
      if (opts.sheetFilter && s.name !== opts.sheetFilter) continue;
      for (const r of s.rows) {
        const hay = Object.values(r.fields).join(' ').toLowerCase();
        if (hay.includes(kw)) {
          hits.push({ sheet: s.name, headers: s.headers, row: r });
        }
      }
    }
    if (opts.json) {
      console.log(JSON.stringify(hits, null, 2));
    } else if (hits.length === 0) {
      console.log(`🔍 未找到包含 "${opts.query}" 的行。`);
    } else {
      for (const h of hits) {
        console.log(`【${h.sheet}】 ${formatRowLabel(h.row.fields, h.row.excelRow)}`);
        console.log(`   ${formatCompactFields(h.row.fields, h.headers)}`);
      }
    }
    return;
  }

  // 仅归档与当前快照一致的往期已实装行（不覆盖尚未实装的新增/修改行）
  if (opts.archiveSyncedOnly) {
    if (!fs.existsSync(opts.snapshot)) {
      console.error('❌ 找不到历史基线快照，无法执行 archive-synced。');
      process.exit(1);
    }
    const oldWb = JSON.parse(fs.readFileSync(opts.snapshot, 'utf8'));
    const oldMap = new Map((oldWb.sheets || []).map((s) => [s.name, s]));
    const updatesBySheet = new Map();
    const archivedLogs = [];

    for (const ns of currentWb.sheets) {
      if (opts.sheetFilter && ns.name !== opts.sheetFilter) continue;
      const os = oldMap.get(ns.name);
      if (!os) continue;
      const d = diffSheet(os, ns);
      const dirtyNewRows = new Set([
        ...d.added.map((r) => r.excelRow),
        ...d.modified.map((m) => m.excelRow),
      ]);

      const sheetUpdates = new Map();
      for (const nr of ns.rows) {
        if (dirtyNewRows.has(nr.excelRow)) continue; // 跳过尚未实装的新改动行
        const targetStatus = getArchivedStatusForRow(nr.fields);
        if (!targetStatus) continue;
        sheetUpdates.set(nr.excelRow, targetStatus);
        archivedLogs.push({
          sheet: ns.name,
          excelRow: nr.excelRow,
          label: formatRowLabel(nr.fields, nr.excelRow),
          from: nr.fields['状态'] || '(空)',
          to: targetStatus,
        });
        // 同步更新旧快照中对应行的状态，保持未实装行的 diff 不丢失
        const matchedOldRow = os.rows.find(
          (or) =>
            (or.fields['序号'] || '') === (nr.fields['序号'] || '') &&
            getIdentityToken(or.fields) === getIdentityToken(nr.fields)
        );
        if (matchedOldRow) {
          matchedOldRow.fields['状态'] = targetStatus;
        }
      }
      if (sheetUpdates.size > 0) {
        updatesBySheet.set(ns.name, sheetUpdates);
      }
    }

    let updatedCount = 0;
    try {
      updatedCount = writeStatusUpdatesToXlsx(opts.xlsx, updatesBySheet);
    } catch (err) {
      if (err && (err.code === 'EBUSY' || err.code === 'EPERM')) {
        console.error(`❌ 无法写入 ${path.basename(opts.xlsx)}：文件正在被 Excel/WPS 占用，请先关闭表格后重试。`);
        process.exit(1);
      }
      throw err;
    }

    if (updatedCount > 0) {
      fs.writeFileSync(opts.snapshot, JSON.stringify(oldWb, null, 2), 'utf8');
    }

    if (opts.json) {
      console.log(JSON.stringify({ archivedCount: updatedCount, items: archivedLogs }, null, 2));
    } else if (updatedCount === 0) {
      console.log('ℹ️ 没有需要补归档状态的往期已实装行。');
    } else {
      console.log(`✅ 已将 ${updatedCount} 条往期已实装记录的 Excel 状态归档：`);
      for (const item of archivedLogs) {
        console.log(`   - 【${item.sheet}】 ${item.label}: ${item.from} --> ${item.to}`);
      }
    }
    return;
  }

  // 直接同步基线模式（自动将已填写具体效果的待处理行在 Excel 中归档为 已实装/已删除）
  if (opts.syncOnly) {
    let archivedCount = 0;
    const archivedLogs = [];

    if (!opts.noXlsxStatus) {
      const updatesBySheet = new Map();
      for (const s of currentWb.sheets) {
        if (opts.sheetFilter && s.name !== opts.sheetFilter) continue;
        const sheetUpdates = new Map();
        for (const r of s.rows) {
          const targetStatus = getArchivedStatusForRow(r.fields);
          if (targetStatus) {
            sheetUpdates.set(r.excelRow, targetStatus);
            archivedLogs.push({
              sheet: s.name,
              label: formatRowLabel(r.fields, r.excelRow),
              from: r.fields['状态'] || '(空)',
              to: targetStatus,
            });
          }
        }
        if (sheetUpdates.size > 0) {
          updatesBySheet.set(s.name, sheetUpdates);
        }
      }

      if (updatesBySheet.size > 0) {
        try {
          archivedCount = writeStatusUpdatesToXlsx(opts.xlsx, updatesBySheet);
          currentWb = parseWorkbook(opts.xlsx);
          totalRows = currentWb.sheets.reduce((acc, s) => acc + s.rows.length, 0);
        } catch (err) {
          if (err && (err.code === 'EBUSY' || err.code === 'EPERM')) {
            console.warn(
              `⚠️ 无法回写 Excel 状态列（${path.basename(opts.xlsx)} 正在被 Excel/WPS 打开占用），本次仅更新基线快照。关闭 Excel 后可运行 archive-synced 补回写状态。`
            );
          } else {
            throw err;
          }
        }
      }
    }

    saveSnapshotFile(opts.snapshot, currentWb, opts.xlsx);
    const summary = currentWb.sheets.map((s) => `${s.name}:${s.rows.length}`).join(', ');
    if (opts.json) {
      console.log(
        JSON.stringify(
          {
            synced: true,
            archivedCount,
            sha256: currentWb.sha256,
            totalRows,
            sheets: currentWb.sheets.map((s) => ({ name: s.name, rows: s.rows.length })),
          },
          null,
          2
        )
      );
    } else {
      if (archivedCount > 0) {
        console.log(`📝 已自动将 Excel 中 ${archivedCount} 条记录的状态归档：`);
        for (const item of archivedLogs) {
          console.log(`   - 【${item.sheet}】 ${item.label}: ${item.from} --> ${item.to}`);
        }
      }
      console.log(`✅ 基线快照已更新: ${opts.snapshot}`);
      console.log(`   共记录 ${totalRows} 行 (${summary})`);
    }
    return;
  }

  const hasSnapshot = fs.existsSync(opts.snapshot);
  const oldWb = hasSnapshot ? JSON.parse(fs.readFileSync(opts.snapshot, 'utf8')) : { sheets: [] };

  const oldMap = new Map((oldWb.sheets || []).map((s) => [s.name, s]));
  const newMap = new Map(currentWb.sheets.map((s) => [s.name, s]));
  const allSheetNames = Array.from(new Set([...oldMap.keys(), ...newMap.keys()]));

  const sheetDiffs = [];
  for (const name of allSheetNames) {
    if (opts.sheetFilter && name !== opts.sheetFilter) continue;
    sheetDiffs.push(diffSheet(oldMap.get(name), newMap.get(name)));
  }

  let snapshotSaved = false;
  if (opts.save || !hasSnapshot) {
    // 首次运行时若尚无基线快照，自动建立初始基线
    saveSnapshotFile(opts.snapshot, currentWb, opts.xlsx);
    snapshotSaved = true;
  }

  const report = {
    sourceFile: path.basename(opts.xlsx),
    sha256: currentWb.sha256,
    previousSha256: oldWb.sha256 || null,
    isFirstSnapshot: !hasSnapshot,
    snapshotSaved,
    totalRows,
    sheets: sheetDiffs,
  };

  if (opts.json) {
    console.log(JSON.stringify(report, null, 2));
  } else {
    printHumanReport(report, {
      isFirstSnapshot: !hasSnapshot,
      snapshotSaved,
      xlsxPath: opts.xlsx,
      pendingOnly: opts.pendingOnly,
    });
  }
}

main();
