export async function sendBackendCallback(payload, config, fetchImpl = fetch) {
  const response = await fetchImpl(config.backendCallbackUrl, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload),
  });

  if (!response.ok) {
    throw new Error(`Backend callback zwrocil HTTP ${response.status}`);
  }

  return response.json();
}
