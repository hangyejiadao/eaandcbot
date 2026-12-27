"""Source-checked, path-free identity for the product's computation context.

The first profile verifies this directory's manifest and runtime source bytes.
That identity is frozen for this module instance, so replay prefixes do not
rehash all modules. Native callers must load a fresh module/process after an
upgrade. The Worker must write its already verified bytes and manifest into the
same directory before importing the adapter. This identifies those source
bytes, not monkey-patched live objects, original-theory certification, or the
authenticity of a caller's declared adjustment evidence.

Bars, observation cutoffs and presentation choices are separately identified by
the adapter's input hash. They are deliberately absent from this profile.
"""

import hashlib
import json
import re
from functools import lru_cache
from pathlib import Path


SCHEMA = 'chanlun.engine-profile.v1'
_SHA256 = re.compile(r'^[0-9a-f]{64}$')
_MODULE = re.compile(r'^[A-Za-z_][A-Za-z0-9_]*\.py$')
_SOURCE_SCOPE = 'manifest_and_runtime_directory_bytes'
_FREEZE_SCOPE = 'successful_first_profile_for_module_instance'
_TEXT_RULES = (
    'profile', 'stroke_policy', 'center_policy', 'confirmation_policy',
    'stroke_confirmation', 'fractal_policy', 'segment_candidate_discovery',
    'initialization', 'definition_mode', 'runtime_output_validation',
    'original_audit_profile', 'web_structure_scope', 'legacy_api_structure_scope',
)
_OPTIONAL_RULES = ('incremental_policy', 'revision_ledger_policy',
                   'engine_profile_policy','segment_incremental_policy',
                   'decomposition_reuse_policy','force_policy','divergence_policy','manual_force_policy','pattern_policy','nesting_policy','observation_model_policy')
_RULE_KEYS = set(_TEXT_RULES + _OPTIONAL_RULES +
                 ('strict_original', 'prefix_immutability_proven',
                  'max_recursive_level','minimum_resolution','supported_timeframes'))
_META_KEYS = {'instrument_id', 'timeframe', 'timestamp_semantics', 'timezone',
              'adjustment', 'adjustment_evidence'}
_EVIDENCE_KEYS = ('source_version', 'adjustment_method', 'factor_sha256')


def _canonical(value):
    return json.dumps(value, sort_keys=True, separators=(',', ':'),
                      ensure_ascii=False, allow_nan=False)


def _digest(value):
    return hashlib.sha256(_canonical(value).encode('utf-8')).hexdigest()


def _text(value, name, *, optional=False, limit=512):
    if optional and (value is None or value == ''):
        return None
    if (type(value) is not str or not value or len(value) > limit
            or value != value.strip() or any(ord(c) < 32 for c in value)):
        raise ValueError('invalid ' + name)
    return value


def _hex(value):
    return type(value) is str and _SHA256.fullmatch(value) is not None


def _rules(manifest):
    rules = {key: _text(manifest.get(key), key) for key in _TEXT_RULES}
    for key in _OPTIONAL_RULES:
        if key in manifest:
            rules[key] = _text(manifest[key], key)
    # These are manifest policy declarations, never caller readiness flags.
    # Neither bounded prefix checks nor a profile hash close the outstanding
    # original-theory or global immutability proof obligations.
    for key in ('strict_original', 'prefix_immutability_proven'):
        if manifest.get(key) is not False:
            raise ValueError(key + ' must remain false for this profile schema')
        rules[key] = False
    level = manifest.get('max_recursive_level')
    if type(level) is not int or not 1 <= level <= 64:
        raise ValueError('invalid max_recursive_level')
    rules['max_recursive_level'] = level
    if manifest.get('minimum_resolution')!='30m':
        raise ValueError('profile requires minimum_resolution 30m')
    periods=manifest.get('supported_timeframes')
    if periods!=['30m','60m','1d','1w']:
        raise ValueError('profile requires the four supported product timeframes')
    rules['minimum_resolution']='30m'
    rules['supported_timeframes']=list(periods)
    return rules


def _runtime_files(value):
    if type(value) is not list or not value:
        raise ValueError('nonempty manifest runtime_files required')
    files, names = [], set()
    for row in value:
        if (type(row) is not dict or set(row) != {'name', 'sha256'}
                or type(row['name']) is not str
                or _MODULE.fullmatch(row['name']) is None
                or not _hex(row['sha256']) or row['name'] in names):
            raise ValueError('invalid or duplicate runtime source entry')
        names.add(row['name'])
        files.append({'name': row['name'], 'sha256': row['sha256']})
    if not {'engine_profile.py', 'product_adapter.py'} <= names:
        raise ValueError('profile and adapter runtime sources required')
    return sorted(files, key=lambda row: row['name'])


def _unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError('duplicate manifest JSON key')
        result[key] = value
    return result


def _nonfinite(_value):
    raise ValueError('nonfinite manifest JSON number')


@lru_cache(maxsize=1)
def _runtime_profile():
    """Keep immutable JSON strings, so returned dicts cannot poison the cache."""
    root = Path(__file__).resolve().parent
    try:
        manifest = json.loads((root / 'manifest.json').read_text(encoding='utf-8'),
                              object_pairs_hook=_unique_object,
                              parse_constant=_nonfinite)
    except (OSError, UnicodeError, ValueError) as error:
        raise ValueError('valid adjacent runtime manifest required') from error
    if type(manifest) is not dict:
        raise ValueError('runtime manifest object required')
    version = _text(manifest.get('engine_version'), 'engine_version', limit=100)
    files = _runtime_files(manifest.get('runtime_files'))
    rules = _rules(manifest)
    adapter = next(row['sha256'] for row in files
                   if row['name'] == 'product_adapter.py')
    if ('adapter_sha256' in manifest
            and manifest['adapter_sha256'] != adapter):
        raise ValueError('adapter manifest digest disagrees with runtime entry')
    for row in files:
        try:
            actual = hashlib.sha256((root / row['name']).read_bytes()).hexdigest()
        except OSError as error:
            raise ValueError('runtime source unavailable: ' + row['name']) from error
        if actual != row['sha256']:
            raise ValueError('runtime source digest mismatch: ' + row['name'])
    source = {'engine_version': version, 'verification_scope': _SOURCE_SCOPE,
              'freeze_scope': _FREEZE_SCOPE, 'runtime_files': files}
    return (version, _canonical(source), _canonical(rules), _digest(source),
            _digest({'engine_version': version, 'rules': rules}))


def _adjustment_evidence(meta):
    """Hash only declared adjustment provenance; do not publish its raw values."""
    market = meta.get('market')
    if market is not None and type(market) is not dict:
        raise ValueError('adjustment metadata market must be an object')
    declared = {}
    for key in _EVIDENCE_KEYS:
        direct = meta.get(key)
        nested = market.get(key) if market is not None else None
        direct = _text(direct, key, optional=True)
        nested = _text(nested, key, optional=True)
        if key == 'factor_sha256':
            direct = direct.lower() if direct is not None else None
            nested = nested.lower() if nested is not None else None
        if direct is not None and nested is not None and direct != nested:
            raise ValueError('conflicting declared adjustment evidence: ' + key)
        value = direct if direct is not None else nested
        if value is None:
            continue
        if key == 'factor_sha256':
            value = value.lower()
            if not _hex(value):
                raise ValueError('invalid factor_sha256')
        declared[key] = value
    return {'status': 'declared_unverified' if declared else 'not_declared',
            'fields': sorted(declared),
            'sha256': _digest(declared) if declared else None}


def _meta_context(meta):
    if type(meta) is not dict:
        raise ValueError('profile metadata object required')
    timeframe = _text(meta.get('timeframe'), 'timeframe', optional=True, limit=20)
    semantics = _text(meta.get('timestamp_semantics'), 'timestamp_semantics',
                      optional=True, limit=30)
    adjustment = _text(meta.get('adjustment'), 'adjustment', optional=True, limit=30)
    if timeframe not in (None, '30m', '60m', '1d', '1w'):
        raise ValueError('invalid profile timeframe')
    if semantics not in (None, 'bar_open', 'bar_close', 'unknown'):
        raise ValueError('invalid profile timestamp_semantics')
    if adjustment not in (None, 'none', 'forward', 'backward', 'unknown'):
        raise ValueError('invalid profile adjustment')
    return {
        'instrument_id': _text(meta.get('instrument_id'), 'instrument_id',
                               optional=True, limit=120),
        'timeframe': timeframe, 'timestamp_semantics': semantics,
        'timezone': _text(meta.get('timezone'), 'timezone', optional=True, limit=100),
        'adjustment': adjustment,
        'adjustment_evidence': _adjustment_evidence(meta),
    }


def _context(payload):
    if type(payload) is not dict:
        raise ValueError('profile payload object required')
    meta = _meta_context(payload.get('meta'))
    if meta['timeframe'] not in ('30m','60m','1d','1w'):
        raise ValueError('profile supports 30m, 60m, 1d and 1w; 5m is unsupported')
    scope=payload.get('structure_scope','base30m')
    if scope not in ('base30m','chart','primary_model'):
        raise ValueError('profile structure_scope must be base30m or primary_model; base5m is unsupported')
    if scope=='chart' and meta['timeframe']!='30m':
        raise ValueError('profile chart scope is only a 30m compatibility alias')
    source=payload.get('base_context');base=None
    if source is not None:
        if type(source) is not dict:
            raise ValueError('profile base_context object required')
        base=_meta_context(source.get('meta'))
        if base['timeframe']!='30m':
            raise ValueError('profile requires actual 30m base_context')
    elif meta['timeframe']=='30m':
        base=_meta_context(payload['meta'])
    scope='primary_model' if scope=='primary_model' else 'base30m'
    return {**meta, 'structure_scope': scope, 'base_context': base}


def profile_for(payload):
    """Return a new configuration profile; never infer readiness from callers."""
    context = _context(payload)
    version, source_json, rules_json, source_fp, rule_fp = _runtime_profile()
    result = {
        'schema': SCHEMA, 'engine_version': version, 'strict_original': False,
        'source_identity': json.loads(source_json), 'rules': json.loads(rules_json),
        'source_fingerprint': source_fp, 'rule_fingerprint': rule_fp,
        'context': context, 'context_fingerprint': _digest(context),
    }
    result['profile_fingerprint'] = _digest(result)
    return result


def _check_evidence(value):
    if (type(value) is not dict
            or set(value) != {'status', 'fields', 'sha256'}
            or type(value['fields']) is not list
            or any(type(key) is not str for key in value['fields'])
            or value['fields'] != sorted(set(value['fields']))
            or not set(value['fields']) <= set(_EVIDENCE_KEYS)):
        return False
    if value['fields']:
        return value['status'] == 'declared_unverified' and _hex(value['sha256'])
    return value['status'] == 'not_declared' and value['sha256'] is None


def _check_meta(value):
    if type(value) is not dict or set(value) != _META_KEYS:
        return False
    if not _check_evidence(value['adjustment_evidence']):
        return False
    # Reuse the public metadata validation, without pretending that the digest
    # itself exposes or authenticates the adjustment values it identifies.
    raw = {key: value[key] for key in _META_KEYS if key != 'adjustment_evidence'}
    normalized = _meta_context(raw)
    return all(normalized[key] == value[key] for key in raw)


def verify_profile(profile):
    """Check internal schema/digest coherence, not disk or external provenance.

    A matching trusted profile/source fingerprint must be compared separately
    when authenticating an imported receipt. Anyone able to rewrite a complete
    untrusted receipt can also recompute its SHA-256 values.
    """
    try:
        expected = {'schema', 'engine_version', 'strict_original', 'source_identity',
                    'rules', 'source_fingerprint', 'rule_fingerprint', 'context',
                    'context_fingerprint', 'profile_fingerprint'}
        if (type(profile) is not dict or set(profile) != expected
                or profile['schema'] != SCHEMA or profile['strict_original'] is not False):
            return False
        version = _text(profile['engine_version'], 'engine_version', limit=100)
        source = profile['source_identity']
        if (type(source) is not dict
                or set(source) != {'engine_version', 'verification_scope',
                                   'freeze_scope', 'runtime_files'}
                or source['engine_version'] != version
                or source['verification_scope'] != _SOURCE_SCOPE
                or source['freeze_scope'] != _FREEZE_SCOPE
                or _runtime_files(source['runtime_files']) != source['runtime_files']):
            return False
        rules = profile['rules']
        if (type(rules) is not dict or not set(rules) <= _RULE_KEYS
                or _rules(rules) != rules):
            return False
        context = profile['context']
        if (type(context) is not dict
                or set(context) != _META_KEYS | {'structure_scope', 'base_context'}
                or context['structure_scope'] not in ('base30m','primary_model')
                or context['timeframe'] not in ('30m','60m','1d','1w')
                or not _check_meta({key: context[key] for key in _META_KEYS})):
            return False
        base = context['base_context']
        if context['timeframe']=='30m' and base is None:
            return False
        if base is not None and (not _check_meta(base) or base['timeframe']!='30m'):
            return False
        wanted = {
            'source_fingerprint': _digest(source),
            'rule_fingerprint': _digest({'engine_version': version, 'rules': rules}),
            'context_fingerprint': _digest(context),
            'profile_fingerprint': _digest({key: value for key, value in profile.items()
                                            if key != 'profile_fingerprint'}),
        }
        return all(_hex(profile[key]) and profile[key] == value
                   for key, value in wanted.items())
    except (ValueError, TypeError, KeyError, OverflowError):
        return False
