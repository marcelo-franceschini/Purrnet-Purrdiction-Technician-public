"""Minimal read-only ECMA-335 metadata reader (stdlib only).

Enough to inspect Unity player assemblies without Mono.Cecil: type definitions, nested types,
type references, field constants, method flags, custom attribute type names and property setters.
"""
from __future__ import annotations

import struct
from dataclasses import dataclass, field
from pathlib import Path

PRIVATE_ACCESS = 0x1  # MethodAttributes.MemberAccessMask == Private
ACCESS_MASK = 0x7

# Coded index definitions: (tag bits, member tables)
_CODED = {
    "TypeDefOrRef": (2, (2, 1, 27)),
    "HasConstant": (2, (4, 8, 23)),
    "HasCustomAttribute": (5, (6, 4, 1, 2, 8, 9, 10, 0, 14, 23, 20, 17, 26, 27, 32, 35, 38, 39, 40, 42, 44, 43)),
    "HasFieldMarshal": (1, (4, 8)),
    "HasDeclSecurity": (2, (2, 6, 32)),
    "MemberRefParent": (3, (2, 1, 26, 6, 27)),
    "HasSemantics": (1, (20, 23)),
    "MethodDefOrRef": (1, (6, 10)),
    "MemberForwarded": (1, (4, 6)),
    "Implementation": (2, (38, 35, 39)),
    "CustomAttributeType": (3, (-1, -1, 6, 10, -1)),
    "ResolutionScope": (2, (0, 26, 35, 1)),
    "TypeOrMethodDef": (1, (2, 6)),
}

# Column kinds: numbers are fixed byte sizes; "S"/"G"/"B" heap indexes; "T:<table>" table index; "C:<name>" coded index.
_SCHEMA: dict[int, list] = {
    0: [2, "S", "G", "G", "G"],
    1: ["C:ResolutionScope", "S", "S"],
    2: [4, "S", "S", "C:TypeDefOrRef", "T:4", "T:6"],
    3: ["T:4"],
    4: [2, "S", "B"],
    5: ["T:6"],
    6: [4, 2, 2, "S", "B", "T:8"],
    7: ["T:8"],
    8: [2, 2, "S"],
    9: ["T:2", "C:TypeDefOrRef"],
    10: ["C:MemberRefParent", "S", "B"],
    11: [2, "C:HasConstant", "B"],
    12: ["C:HasCustomAttribute", "C:CustomAttributeType", "B"],
    13: ["C:HasFieldMarshal", "B"],
    14: [2, "C:HasDeclSecurity", "B"],
    15: [2, 4, "T:2"],
    16: [4, "T:4"],
    17: ["B"],
    18: ["T:2", "T:20"],
    19: ["T:20"],
    20: [2, "S", "C:TypeDefOrRef"],
    21: ["T:2", "T:23"],
    22: ["T:23"],
    23: [2, "S", "B"],
    24: [2, "T:6", "C:HasSemantics"],
    25: ["T:2", "C:MethodDefOrRef", "C:MethodDefOrRef"],
    26: ["S"],
    27: ["B"],
    28: [2, "C:MemberForwarded", "S", "T:26"],
    29: [4, "T:4"],
    30: [4, 4],
    31: [4],
    32: [4, 2, 2, 2, 2, 4, "B", "S", "S"],
    33: [4],
    34: [4, 4, 4],
    35: [2, 2, 2, 2, 4, "B", "S", "S", "B"],
    36: [4, "T:35"],
    37: [4, 4, 4, "T:35"],
    38: [4, "S", "B"],
    39: [4, 4, "S", "S", "C:Implementation"],
    40: [4, 4, "S", "C:Implementation"],
    41: ["T:2", "T:2"],
    42: [2, 2, "C:TypeOrMethodDef", "S"],
    43: ["C:MethodDefOrRef", "B"],
    44: ["T:42", "C:TypeDefOrRef"],
}


@dataclass
class FieldInfo:
    name: str
    constant: object | None = None


@dataclass
class MethodInfo:
    name: str
    flags: int
    attribute_types: list[str] = field(default_factory=list)

    @property
    def is_private(self) -> bool:
        return (self.flags & ACCESS_MASK) == PRIVATE_ACCESS


@dataclass
class PropertyInfo:
    name: str
    setter: MethodInfo | None = None


@dataclass
class TypeInfo:
    namespace: str
    name: str
    declaring: "TypeInfo | None" = None
    fields: list[FieldInfo] = field(default_factory=list)
    methods: list[MethodInfo] = field(default_factory=list)
    properties: list[PropertyInfo] = field(default_factory=list)

    @property
    def full_name(self) -> str:
        if self.declaring is not None:
            return f"{self.declaring.full_name}/{self.name}"
        return f"{self.namespace}.{self.name}" if self.namespace else self.name


class MetadataError(ValueError):
    pass


class Assembly:
    def __init__(self, path: str | Path) -> None:
        self.path = Path(path)
        self._data = self.path.read_bytes()
        self._parse()

    # ------------------------------------------------------------------ PE / metadata root
    def _parse(self) -> None:
        d = self._data
        if d[:2] != b"MZ":
            raise MetadataError("Not a PE file")
        pe = struct.unpack_from("<I", d, 0x3C)[0]
        if d[pe:pe + 4] != b"PE\0\0":
            raise MetadataError("Missing PE signature")
        sections_count = struct.unpack_from("<H", d, pe + 6)[0]
        optional_size = struct.unpack_from("<H", d, pe + 20)[0]
        optional = pe + 24
        magic = struct.unpack_from("<H", d, optional)[0]
        directories = optional + (96 if magic == 0x10B else 112)
        cli_rva = struct.unpack_from("<I", d, directories + 14 * 8)[0]
        if not cli_rva:
            raise MetadataError("Not a .NET assembly")
        section_table = optional + optional_size
        self._sections = []
        for index in range(sections_count):
            base = section_table + index * 40
            virtual_size, virtual_address, raw_size, raw_pointer = struct.unpack_from("<IIII", d, base + 8)
            self._sections.append((virtual_address, max(virtual_size, raw_size), raw_pointer))
        cli = self._offset(cli_rva)
        metadata_rva = struct.unpack_from("<I", d, cli + 8)[0]
        root = self._offset(metadata_rva)
        if struct.unpack_from("<I", d, root)[0] != 0x424A5342:
            raise MetadataError("Missing metadata signature")
        version_length = struct.unpack_from("<I", d, root + 12)[0]
        pos = root + 16 + version_length
        stream_count = struct.unpack_from("<H", d, pos + 2)[0]
        pos += 4
        streams: dict[str, tuple[int, int]] = {}
        for _ in range(stream_count):
            offset, size = struct.unpack_from("<II", d, pos)
            end = d.index(b"\0", pos + 8)
            streams[d[pos + 8:end].decode("ascii")] = (root + offset, size)
            pos = (end + 4) & ~3
        table_stream = streams.get("#~") or streams.get("#-")
        if table_stream is None or "#Strings" not in streams:
            raise MetadataError("Missing metadata streams")
        self._strings = streams["#Strings"][0]
        self._blob = streams.get("#Blob", (0, 0))[0]
        self._read_tables(table_stream[0])

    def _offset(self, rva: int) -> int:
        for virtual_address, size, raw_pointer in self._sections:
            if virtual_address <= rva < virtual_address + size:
                return rva - virtual_address + raw_pointer
        raise MetadataError(f"RVA not in any section: {rva:#x}")

    # ------------------------------------------------------------------ tables
    def _read_tables(self, start: int) -> None:
        d = self._data
        heap_sizes = d[start + 6]
        valid, = struct.unpack_from("<Q", d, start + 8)
        pos = start + 24
        self._rows = [0] * 64
        for table in range(64):
            if valid >> table & 1:
                self._rows[table] = struct.unpack_from("<I", d, pos)[0]
                pos += 4
        heap = {"S": 4 if heap_sizes & 1 else 2, "G": 4 if heap_sizes & 2 else 2, "B": 4 if heap_sizes & 4 else 2}
        coded = {}
        for name, (bits, tables) in _CODED.items():
            largest = max((self._rows[t] for t in tables if t >= 0), default=0)
            coded[name] = 4 if largest >= (1 << (16 - bits)) else 2

        def width(kind) -> int:
            if isinstance(kind, int):
                return kind
            if kind in heap:
                return heap[kind]
            if kind.startswith("T:"):
                return 4 if self._rows[int(kind[2:])] >= 65536 else 2
            return coded[kind[2:]]

        self._tables: dict[int, list[tuple]] = {}
        for table in range(45):
            count = self._rows[table]
            if not count:
                continue
            schema = _SCHEMA[table]
            widths = [width(kind) for kind in schema]
            rows = []
            for _ in range(count):
                row = []
                for w in widths:
                    row.append(int.from_bytes(d[pos:pos + w], "little"))
                    pos += w
                rows.append(tuple(row))
            self._tables[table] = rows
        self._coded_bits = {name: bits for name, (bits, _) in _CODED.items()}

    def _decode(self, name: str, value: int) -> tuple[int, int]:
        """Return (table, 1-based row) for a coded index."""
        bits, tables = _CODED[name]
        return tables[value & ((1 << bits) - 1)], value >> bits

    def _string(self, index: int) -> str:
        start = self._strings + index
        return self._data[start:self._data.index(b"\0", start)].decode("utf-8")

    def _blob_bytes(self, index: int) -> bytes:
        d, p = self._data, self._blob + index
        first = d[p]
        if first & 0x80 == 0:
            length, p = first, p + 1
        elif first & 0xC0 == 0x80:
            length, p = ((first & 0x3F) << 8) | d[p + 1], p + 2
        else:
            length, p = ((first & 0x1F) << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3], p + 4
        return d[p:p + length]

    def _row(self, table: int, number: int) -> tuple:
        return self._tables[table][number - 1]

    # ------------------------------------------------------------------ public model
    def type_ref_names(self) -> set[str]:
        return {self._string(row[1]) for row in self._tables.get(1, [])}

    def types(self) -> list[TypeInfo]:
        type_rows = self._tables.get(2, [])
        field_rows, method_rows = self._tables.get(4, []), self._tables.get(6, [])
        infos = [TypeInfo(self._string(r[2]), self._string(r[1])) for r in type_rows]
        for nested, enclosing in self._tables.get(41, []):
            infos[nested - 1].declaring = infos[enclosing - 1]

        constants: dict[int, object] = {}
        for kind, parent, blob in self._tables.get(11, []):
            table, number = self._decode("HasConstant", parent)
            if table == 4:
                constants[number] = self._constant(kind & 0xFF, self._blob_bytes(blob))
        fields = [FieldInfo(self._string(r[1]), constants.get(i + 1)) for i, r in enumerate(field_rows)]
        methods = [MethodInfo(self._string(r[3]), r[2]) for r in method_rows]
        owner_of_method = {}
        for i, row in enumerate(type_rows):
            first_field, first_method = row[4], row[5]
            last_field = type_rows[i + 1][4] if i + 1 < len(type_rows) else len(field_rows) + 1
            last_method = type_rows[i + 1][5] if i + 1 < len(type_rows) else len(method_rows) + 1
            infos[i].fields = fields[first_field - 1:last_field - 1]
            infos[i].methods = methods[first_method - 1:last_method - 1]
            for m in range(first_method, last_method):
                owner_of_method[m] = infos[i]

        type_ref_name = {i + 1: self._string(r[1]) for i, r in enumerate(self._tables.get(1, []))}
        for parent, attr_type, _blob in self._tables.get(12, []):
            table, number = self._decode("HasCustomAttribute", parent)
            if table != 6:
                continue
            ctor_table, ctor = self._decode("CustomAttributeType", attr_type)
            if ctor_table == 10:
                scope_table, scope = self._decode("MemberRefParent", self._row(10, ctor)[0])
                name = type_ref_name.get(scope, "") if scope_table == 1 else (infos[scope - 1].name if scope_table == 2 else "")
            else:
                owner = owner_of_method.get(ctor)
                name = owner.name if owner else ""
            methods[number - 1].attribute_types.append(name)

        setters = {}
        for semantics, method, association in self._tables.get(24, []):
            table, number = self._decode("HasSemantics", association)
            if table == 23 and semantics & 0x1:
                setters[number] = methods[method - 1]
        property_rows = self._tables.get(23, [])
        for owner, first in self._tables.get(21, []):
            map_index = self._tables[21].index((owner, first))
            last = self._tables[21][map_index + 1][1] if map_index + 1 < len(self._tables[21]) else len(property_rows) + 1
            infos[owner - 1].properties = [PropertyInfo(self._string(property_rows[p - 1][1]), setters.get(p)) for p in range(first, last)]
        return infos

    @staticmethod
    def _constant(kind: int, blob: bytes) -> object | None:
        if kind == 0x0E:
            return blob.decode("utf-16-le")
        formats = {0x02: "<?", 0x04: "<b", 0x05: "<B", 0x06: "<h", 0x07: "<H", 0x08: "<i", 0x09: "<I", 0x0A: "<q", 0x0B: "<Q", 0x0C: "<f", 0x0D: "<d"}
        return struct.unpack(formats[kind], blob)[0] if kind in formats else None
