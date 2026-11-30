const addressLookupCache = new Map();
let lastAddressLookupAt = 0;

document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('[data-location-picker]').forEach(container => {
        const mapElement = document.getElementById(container.dataset.mapId);
        const latitudeInput = document.getElementById(container.dataset.latitudeInput);
        const longitudeInput = document.getElementById(container.dataset.longitudeInput);
        const status = document.getElementById(container.dataset.statusId);
        const locateButton = document.getElementById(container.dataset.locateButtonId);
        const geocodeButton = document.getElementById(container.dataset.geocodeButtonId);
        const addressInputs = (container.dataset.addressInputs || '')
            .split(',')
            .map(id => document.getElementById(id.trim()))
            .filter(Boolean);
        const form = container.closest('form');
        if (!mapElement || !latitudeInput || !longitudeInput || !status || !form || !window.L) return;

        const defaultCenter = [20.5937, 78.9629];
        const map = L.map(mapElement).setView(defaultCenter, 5);
        L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
            attribution: '&copy; OpenStreetMap contributors'
        }).addTo(map);

        let marker;
        const isValidPosition = (latitude, longitude) =>
            Number.isFinite(latitude) && Number.isFinite(longitude) &&
            latitude >= -90 && latitude <= 90 &&
            longitude >= -180 && longitude <= 180 &&
            (latitude !== 0 || longitude !== 0);

        const setPosition = (latitude, longitude, zoom = 13) => {
            if (!isValidPosition(latitude, longitude)) return false;
            latitudeInput.value = latitude.toFixed(6);
            longitudeInput.value = longitude.toFixed(6);
            const position = [latitude, longitude];
            if (marker) marker.setLatLng(position);
            else marker = L.marker(position).addTo(map);
            map.setView(position, zoom);
            status.textContent = `Selected coordinates: ${latitude.toFixed(6)}, ${longitude.toFixed(6)}.`;
            return true;
        };

        const geocodeAddress = async () => {
            const query = addressInputs.map(input => input.value.trim()).filter(Boolean).join(', ');
            if (!query) {
                status.textContent = 'Enter an address, district, or state before searching.';
                return false;
            }

            const cacheKey = query.toLocaleLowerCase();
            const cachedPosition = addressLookupCache.get(cacheKey);
            if (cachedPosition) return setPosition(cachedPosition.latitude, cachedPosition.longitude);

            status.textContent = 'Searching this address with OpenStreetMap...';
            try {
                const waitMilliseconds = Math.max(0, 1100 - (Date.now() - lastAddressLookupAt));
                if (waitMilliseconds > 0) await new Promise(resolve => window.setTimeout(resolve, waitMilliseconds));
                lastAddressLookupAt = Date.now();
                const url = new URL('https://nominatim.openstreetmap.org/search');
                url.search = new URLSearchParams({ q: query, format: 'jsonv2', limit: '1' }).toString();
                const response = await fetch(url, { headers: { Accept: 'application/json' } });
                if (!response.ok) throw new Error('Address lookup is unavailable.');
                const results = await response.json();
                const position = results.length
                    ? { latitude: Number(results[0].lat), longitude: Number(results[0].lon) }
                    : null;
                if (!position || !setPosition(position.latitude, position.longitude)) {
                    status.textContent = 'No map point was found for this address. Click the map or enter coordinates instead.';
                    return false;
                }
                addressLookupCache.set(cacheKey, position);
                return true;
            } catch (error) {
                console.error('Address geocoding failed.', error);
                status.textContent = 'Address lookup is unavailable. Click the map or enter coordinates instead.';
                return false;
            }
        };

        const latitude = Number(latitudeInput.value);
        const longitude = Number(longitudeInput.value);
        if (isValidPosition(latitude, longitude)) setPosition(latitude, longitude, 13);

        map.on('click', event => setPosition(event.latlng.lat, event.latlng.lng));
        [latitudeInput, longitudeInput].forEach(input => {
            input.addEventListener('input', () => {
                const enteredLatitude = Number(latitudeInput.value);
                const enteredLongitude = Number(longitudeInput.value);
                if (isValidPosition(enteredLatitude, enteredLongitude)) {
                    setPosition(enteredLatitude, enteredLongitude, 13);
                }
            });
        });

        locateButton?.addEventListener('click', () => {
            if (!navigator.geolocation) {
                status.textContent = 'This browser does not support device location. Click the map or enter coordinates.';
                return;
            }
            status.textContent = 'Finding your current location...';
            navigator.geolocation.getCurrentPosition(
                position => setPosition(position.coords.latitude, position.coords.longitude),
                error => {
                    status.textContent = error.code === error.PERMISSION_DENIED
                        ? 'Location permission was denied. Click the map or enter coordinates.'
                        : 'Could not determine your location. Click the map or enter coordinates.';
                },
                { enableHighAccuracy: true, timeout: 10000 }
            );
        });

        geocodeButton?.addEventListener('click', async () => {
            geocodeButton.disabled = true;
            try {
                await geocodeAddress();
            } finally {
                geocodeButton.disabled = false;
            }
        });

        let allowSubmit = false;
        let submitInProgress = false;
        form.addEventListener('submit', event => {
            if (allowSubmit) {
                allowSubmit = false;
                return;
            }
            const latitude = Number(latitudeInput.value);
            const longitude = Number(longitudeInput.value);
            if (!isValidPosition(latitude, longitude)) {
                event.preventDefault();
                if (submitInProgress) return;
                submitInProgress = true;
                geocodeAddress().then(found => {
                    if (found) {
                        allowSubmit = true;
                        if (event.submitter) form.requestSubmit(event.submitter);
                        else form.requestSubmit();
                    }
                }).finally(() => {
                    submitInProgress = false;
                });
                mapElement.scrollIntoView({ behavior: 'smooth', block: 'center' });
            }
        });

        window.setTimeout(() => map.invalidateSize(), 0);
    });
});
