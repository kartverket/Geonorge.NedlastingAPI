# OPA Policies

This directory contains OPA (Open Policy Agent) policies for testing and development purposes.

## Structure

- `download/download.rego` - Main download authorization policy
- `.manifest` - OPA bundle manifest

## Building the Bundle

To build an OPA bundle from this directory:

```bash
opa build -b .policies/opa -o bundle.tar.gz
```

## Linting and Checking

```bash
# Regal picks up .policies/.regal/config.yaml automatically
regal lint .policies/opa

# Type-checks policies against the input contract sent by OpaClient.cs
opa check --strict --schema .policies/opa-schemas/input.json .policies/opa
```

## Testing Policies

To test the policies locally:

```bash
# Static test
opa test .policies/opa -v

# Run OPA with the policy
opa run --server .policies/opa/

# Test a request
curl -X POST http://localhost:8181/v1/data/download/can_order \
  -H "Content-Type: application/json" \
  -d '{"input": {"token": "<access-token>"}}'
```
