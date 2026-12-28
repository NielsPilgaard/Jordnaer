/**
 * Leaflet.js interop for Blazor map search functionality
 * Provides map initialization, interaction, and radius visualization
 */

window.leafletInterop = {
  maps: {},

  // Primary color from Jordnaer design system (MØDE blue)
  get primaryColor() {
    return getComputedStyle(document.documentElement)
      .getPropertyValue("--color-moede")
      .trim();
  },

  /**
   * Loads Leaflet and the marker cluster plugin the first time a map is shown
   * @returns {Promise<void>}
   */
  ensureLoaded: function () {
    return assetLoader.load(
      [
        {
          url: "https://unpkg.com/leaflet@1.9.4/dist/leaflet.css",
          integrity: "sha256-p4NxAoJBhIIN+hmNHrzRCf9tD/miZyoHS5obTRR9BMY=",
        },
        {
          url: "https://unpkg.com/leaflet.markercluster@1.5.3/dist/MarkerCluster.css",
          integrity:
            "sha384-pmjIAcz2bAn0xukfxADbZIb3t8oRT9Sv0rvO+BR5Csr6Dhqq+nZs59P0pPKQJkEV",
        },
        { url: assetLoader.urls.markerClusterCss },
      ],
      [
        {
          url: "https://unpkg.com/leaflet@1.9.4/dist/leaflet.js",
          integrity: "sha256-20nQCchB9co0qIjJZRGuk2/Z9VM+kNiyxNV1lvTlZBo=",
        },
        {
          url: "https://unpkg.com/leaflet.markercluster@1.5.3/dist/leaflet.markercluster.js",
          integrity:
            "sha384-eXVCORTRlv4FUUgS/xmOyr66XBVraen8ATNLMESp92FKXLAMiKkerixTiBvXriZr",
        },
      ],
    );
  },

  /**
   * Initializes a Leaflet map instance
   * @param {string} mapId - The HTML element ID for the map container
   * @param {number} lat - Initial latitude
   * @param {number} lng - Initial longitude
   * @param {number} zoom - Initial zoom level
   * @returns {Promise<boolean>} Success status
   */
  initializeMap: async function (mapId, lat, lng, zoom) {
    try {
      await this.ensureLoaded();

      // The visitor may have left the page while Leaflet was loading
      if (!document.getElementById(mapId)) {
        return false;
      }

      if (this.maps[mapId]) {
        this.maps[mapId].map.remove();
      }

      const map = L.map(mapId).setView([lat, lng], zoom);

      // Add OpenStreetMap tile layer (free, no API key required)
      L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
        attribution:
          '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
        maxZoom: 19,
      }).addTo(map);

      this.maps[mapId] = {
        map: map,
        circle: null,
        marker: null,
        markerClusterGroup: null,
      };

      return true;
    } catch (error) {
      console.error("Error initializing map:", error);
      return false;
    }
  },

  /**
   * Sets up click handler for map that calls back to C#
   * @param {string} mapId - The map instance ID
   * @param {object} dotNetHelper - DotNetObjectReference for callbacks
   * @returns {boolean} Success status
   */
  setupClickHandler: function (mapId, dotNetHelper) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      mapInstance.map.on("click", function (e) {
        dotNetHelper.invokeMethodAsync(
          "OnMapClicked",
          e.latlng.lat,
          e.latlng.lng,
        );
      });

      return true;
    } catch (error) {
      console.error("Error setting up click handler:", error);
      return false;
    }
  },

  /**
   * Updates or creates a circle to show search radius
   * @param {string} mapId - The map instance ID
   * @param {number} lat - Center latitude
   * @param {number} lng - Center longitude
   * @param {number} radiusKm - Radius in kilometers
   * @param {boolean} fitBounds - Whether to adjust the map view to fit the circle
   * @returns {boolean} Success status
   */
  updateSearchRadius: function (mapId, lat, lng, radiusKm, fitBounds = false) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      // Remove existing circle if any
      if (mapInstance.circle) {
        mapInstance.circle.remove();
      }

      // Create new circle (radius in meters)
      const radiusMeters = radiusKm * 1000;
      mapInstance.circle = L.circle([lat, lng], {
        color: this.primaryColor,
        fillColor: this.primaryColor,
        fillOpacity: 0.15,
        radius: radiusMeters,
      }).addTo(mapInstance.map);

      // Optionally fit the map to show the entire circle
      if (fitBounds) {
        const bounds = mapInstance.circle.getBounds();
        mapInstance.map.fitBounds(bounds, {
          padding: [50, 50],
          maxZoom: 15,
        });
      }

      return true;
    } catch (error) {
      console.error("Error updating search radius:", error);
      return false;
    }
  },

  /**
   * Centers the map on a specific location
   * @param {string} mapId - The map instance ID
   * @param {number} lat - Latitude
   * @param {number} lng - Longitude
   * @param {number} zoom - Zoom level (optional, uses current if not provided)
   * @returns {boolean} Success status
   */
  centerMap: function (mapId, lat, lng, zoom) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      if (zoom !== undefined && zoom !== null) {
        mapInstance.map.setView([lat, lng], zoom);
      } else {
        mapInstance.map.panTo([lat, lng]);
      }

      return true;
    } catch (error) {
      console.error("Error centering map:", error);
      return false;
    }
  },

  /**
   * Adds or updates a marker at the search location
   * @param {string} mapId - The map instance ID
   * @param {number} lat - Latitude
   * @param {number} lng - Longitude
   * @returns {boolean} Success status
   */
  updateMarker: function (mapId, lat, lng) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      // Remove existing marker if any
      if (mapInstance.marker) {
        mapInstance.marker.remove();
      }

      // Add new marker
      mapInstance.marker = L.marker([lat, lng]).addTo(mapInstance.map);

      return true;
    } catch (error) {
      console.error("Error updating marker:", error);
      return false;
    }
  },

  /**
   * Removes the search marker
   * @param {string} mapId - The map instance ID
   * @returns {boolean} Success status
   */
  removeMarker: function (mapId) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      if (mapInstance.marker) {
        mapInstance.marker.remove();
        mapInstance.marker = null;
      }

      return true;
    } catch (error) {
      console.error("Error removing marker:", error);
      return false;
    }
  },

  /**
   * Removes the search radius circle
   * @param {string} mapId - The map instance ID
   * @returns {boolean} Success status
   */
  removeSearchRadius: function (mapId) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      if (mapInstance.circle) {
        mapInstance.circle.remove();
        mapInstance.circle = null;
      }

      return true;
    } catch (error) {
      console.error("Error removing search radius:", error);
      return false;
    }
  },

  /**
   * Disposes of a map instance
   * @param {string} mapId - The map instance ID
   * @returns {boolean} Success status
   */
  disposeMap: function (mapId) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        return true; // Already disposed
      }

      // The cards stay on the page when only the map is closed
      mapInstance.stopHighlighting?.();

      if (mapInstance.circle) {
        mapInstance.circle.remove();
      }
      if (mapInstance.marker) {
        mapInstance.marker.remove();
      }
      if (mapInstance.markerClusterGroup) {
        mapInstance.markerClusterGroup.clearLayers();
        mapInstance.map.removeLayer(mapInstance.markerClusterGroup);
      }
      if (mapInstance.map) {
        mapInstance.map.remove();
      }

      delete this.maps[mapId];
      return true;
    } catch (error) {
      console.error("Error disposing map:", error);
      return false;
    }
  },

  /**
   * Creates a custom icon for a group marker
   * @param {object} group - Group data with profilePictureUrl and name
   * @returns {L.DivIcon} Custom Leaflet icon
   */
  createGroupIcon: function (group) {
    const size = 40;
    let iconHtml;

    if (group.profilePictureUrl) {
      iconHtml = `<img src="${this.escapeAttribute(group.profilePictureUrl)}" alt="${this.escapeAttribute(group.name)}" />`;
    } else {
      const initial = group.name ? group.name.charAt(0).toUpperCase() : "?";
      iconHtml = `<span class="group-marker-initial">${this.escapeHtml(initial)}</span>`;
    }

    return L.divIcon({
      className: "group-marker-icon",
      html: iconHtml,
      iconSize: [size, size],
      iconAnchor: [size / 2, size / 2],
      popupAnchor: [0, -size / 2],
    });
  },

  /**
   * Creates popup content HTML for a group
   * @param {object} group - Group data
   * @returns {string} HTML string for popup content
   */
  createGroupPopupContent: function (group) {
    // Build the avatar section
    let avatarContent;
    if (group.profilePictureUrl) {
      avatarContent = `<img src="${this.escapeAttribute(group.profilePictureUrl)}" alt="${this.escapeAttribute(group.name)}" />`;
    } else {
      const initial = group.name ? group.name.charAt(0).toUpperCase() : "?";
      avatarContent = `<span class="group-initial">${this.escapeHtml(initial)}</span>`;
    }

    // Build the location string
    let locationHtml = "";
    if (group.zipCode || group.city) {
      const locationParts = [];
      if (group.zipCode) locationParts.push(group.zipCode);
      if (group.city) locationParts.push(group.city);
      const locationText = locationParts.join(", ");
      locationHtml = `
                <div class="group-popup-location">
                    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="currentColor">
                        <path d="M12 2C8.13 2 5 5.13 5 9c0 5.25 7 13 7 13s7-7.75 7-13c0-3.87-3.13-7-7-7zm0 9.5c-1.38 0-2.5-1.12-2.5-2.5s1.12-2.5 2.5-2.5 2.5 1.12 2.5 2.5-1.12 2.5-2.5 2.5z"/>
                    </svg>
                    <span>${this.escapeHtml(locationText)}</span>
                </div>
            `;
    }

    // Build description
    let descriptionHtml = "";
    if (group.shortDescription) {
      descriptionHtml = `<div class="group-popup-description">${this.escapeHtml(group.shortDescription)}</div>`;
    }

    // Build website URL section
    let websiteHtml = "";
    if (group.websiteUrl) {
      // Validate URL protocol to prevent XSS via javascript: or other dangerous schemes
      let isValidUrl = false;
      try {
        const parsedUrl = new URL(group.websiteUrl);
        isValidUrl =
          parsedUrl.protocol === "http:" || parsedUrl.protocol === "https:";
      } catch (e) {
        // Invalid URL, skip rendering
        isValidUrl = false;
      }

      if (isValidUrl) {
        websiteHtml = `
                <div class="group-popup-website">
                    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="currentColor">
                        <path d="M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm-1 17.93c-3.95-.49-7-3.85-7-7.93 0-.62.08-1.21.21-1.79L9 15v1c0 1.1.9 2 2 2v1.93zm6.9-2.54c-.26-.81-1-1.39-1.9-1.39h-1v-3c0-.55-.45-1-1-1H8v-2h2c.55 0 1-.45 1-1V7h2c1.1 0 2-.9 2-2v-.41c2.93 1.19 5 4.06 5 7.41 0 2.08-.8 3.97-2.1 5.39z"/>
                    </svg>
                    <a href="${this.escapeAttribute(group.websiteUrl)}" target="_blank" rel="noopener">${this.escapeHtml(group.websiteUrl)}</a>
                </div>
            `;
      }
    }

    // Build the full popup
    // Only use websiteUrl for the primary button if it is on the hjemlo.dk domain
    let isHjemUrl = false;
    if (group.websiteUrl) {
      try {
        const parsedGroupUrl = new URL(group.websiteUrl);
        isHjemUrl =
          (parsedGroupUrl.protocol === "http:" ||
            parsedGroupUrl.protocol === "https:") &&
          (parsedGroupUrl.hostname === "www.hjemlo.dk" ||
            parsedGroupUrl.hostname === "hjemlo.dk");
      } catch (e) {
        // Invalid URL — treat as not a HJEM URL
      }
    }

    const safeName = group.name != null ? encodeURIComponent(group.name) : "";
    const groupUrl = isHjemUrl ? group.websiteUrl : `/groups/${safeName}`;
    const groupUrlTarget = isHjemUrl
      ? ' target="_blank" rel="noopener noreferrer"'
      : "";

    return `
            <div class="group-popup-content">
                <div class="group-popup-header">
                    <div class="group-popup-avatar">
                        ${avatarContent}
                    </div>
                    <h3 class="group-popup-title">${this.escapeHtml(group.name)}</h3>
                </div>
                <div class="group-popup-body">
                    ${locationHtml}
                    ${descriptionHtml}
                    ${websiteHtml}
                    <a href="${this.escapeAttribute(groupUrl)}"${groupUrlTarget} class="group-popup-link">
                        <span>Se gruppe</span>
                        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="currentColor">
                            <path d="M12 4l-1.41 1.41L16.17 11H4v2h12.17l-5.58 5.59L12 20l8-8z"/>
                        </svg>
                    </a>
                </div>
            </div>
        `;
  },

  /**
   * Escapes HTML special characters to prevent XSS
   * @param {string} text - Text to escape
   * @returns {string} Escaped text
   */
  escapeHtml: function (text) {
    if (!text) return "";
    const div = document.createElement("div");
    div.textContent = text;
    return div.innerHTML;
  },

  /**
   * Escapes a string for safe use in HTML attributes
   * @param {string} text - Text to escape for attribute context
   * @returns {string} Escaped text safe for use in attributes
   */
  escapeAttribute: function (text) {
    if (!text) return "";
    return text
      .replace(/&/g, "&amp;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;");
  },

  /**
   * Updates group markers on the map with clustering
   * @param {string} mapId - The map instance ID
   * @param {Array} groups - Array of group objects with lat, lng, and group info
   * @returns {boolean} Success status
   */
  updateGroupMarkers: function (mapId, groups) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      // Guard against null/undefined groups array
      if (!groups) {
        groups = [];
      }

      // Remove existing cluster group if any
      if (mapInstance.markerClusterGroup) {
        mapInstance.markerClusterGroup.clearLayers();
        mapInstance.map.removeLayer(mapInstance.markerClusterGroup);
      }

      // Create marker cluster group with custom options
      mapInstance.markerClusterGroup = L.markerClusterGroup({
        showCoverageOnHover: false,
        maxClusterRadius: 60,
        spiderfyOnMaxZoom: true,
        disableClusteringAtZoom: 18,
        iconCreateFunction: function (cluster) {
          const count = cluster.getChildCount();
          let sizeClass = "marker-cluster-small";
          let size = 40;

          if (count >= 100) {
            sizeClass = "marker-cluster-large";
            size = 44;
          } else if (count >= 10) {
            sizeClass = "marker-cluster-medium";
            size = 40;
          }

          return L.divIcon({
            html: "<div>" + count + "</div>",
            className: "marker-cluster " + sizeClass,
            iconSize: L.point(size, size),
          });
        },
      });

      // Build all markers
      const allMarkers = [];
      if (groups.length > 0) {
        groups.forEach((group) => {
          // Skip groups without valid coordinates
          if (
            group.latitude == null ||
            group.longitude == null ||
            isNaN(group.latitude) ||
            isNaN(group.longitude)
          ) {
            return;
          }

          const marker = L.marker([group.latitude, group.longitude], {
            icon: this.createGroupIcon(group),
          });
          marker.groupId = group.id;

          // Create and bind popup
          const popupContent = this.createGroupPopupContent(group);
          marker.bindPopup(popupContent, {
            className: "group-popup",
            maxWidth: 300,
            minWidth: 250,
          });

          allMarkers.push(marker);
        });
      }

      // Detect and offset duplicate coordinates so each marker is individually clickable
      const coordKey = (lat, lng) => `${lat.toFixed(5)},${lng.toFixed(5)}`;
      const byCoord = {};
      allMarkers.forEach((m) => {
        const ll = m.getLatLng();
        const key = coordKey(ll.lat, ll.lng);
        (byCoord[key] = byCoord[key] || []).push(m);
      });

      Object.values(byCoord).forEach((bucket) => {
        if (bucket.length <= 1) return;
        const offsetMeters = 25;
        const angleStep = (2 * Math.PI) / bucket.length;
        bucket.forEach((marker, i) => {
          if (i === 0) return; // keep one marker at the true coordinate
          const ll = marker.getLatLng();
          const angle = i * angleStep;
          const dLat = (offsetMeters / 111320) * Math.cos(angle);
          const dLng =
            (offsetMeters / (111320 * Math.cos((ll.lat * Math.PI) / 180))) *
            Math.sin(angle);
          marker.setLatLng([ll.lat + dLat, ll.lng + dLng]);
        });
      });

      // Add all markers to cluster group
      mapInstance.markerClusterGroup.addLayers(allMarkers);

      // Add cluster group to map
      mapInstance.map.addLayer(mapInstance.markerClusterGroup);

      // The highlighted pin was replaced
      mapInstance.updateHighlight?.();

      return true;
    } catch (error) {
      console.error("Error updating group markers:", error);
      return false;
    }
  },

  /**
   * Highlights a group's pin, or the cluster it's part of, while its card has the mouse or focus
   * @param {string} mapId - The map instance ID
   * @param {string} cardsId - ID of the element with the cards
   * @returns {boolean} Success status
   */
  highlightPinsFromCards: function (mapId, cardsId) {
    const cards = document.getElementById(cardsId);
    const mapInstance = this.maps[mapId];
    if (!cards || !mapInstance) {
      return false;
    }

    let hovered = null;
    let focused = null;
    let pin = null;
    const getCard = (event) => event.target.closest("[data-group-id]");
    const findMarker = (card) =>
      card?.isConnected
        ? mapInstance.markerClusterGroup
            ?.getLayers()
            .find((marker) => marker.groupId === card.dataset.groupId)
        : undefined;
    const update = () => {
      pin?.classList.remove("highlighted");
      const marker = findMarker(hovered) ?? findMarker(focused);
      pin = marker
        ? (mapInstance.markerClusterGroup
            .getVisibleParent(marker)
            ?.getElement() ?? null)
        : null;
      pin?.classList.add("highlighted");
    };

    const listeners = new AbortController();
    const listen = (type, handle) =>
      cards.addEventListener(
        type,
        (event) => {
          handle(event);
          update();
        },
        { signal: listeners.signal },
      );
    listen("pointerover", (event) => (hovered = getCard(event)));
    listen("pointerleave", () => (hovered = null));
    listen("focusin", (event) => (focused = getCard(event)));
    listen("focusout", () => (focused = null));

    mapInstance.updateHighlight = update;
    mapInstance.stopHighlighting = () => listeners.abort();
    return true;
  },

  /**
   * Clears all group markers from the map
   * @param {string} mapId - The map instance ID
   * @returns {boolean} Success status
   */
  clearGroupMarkers: function (mapId) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return false;
      }

      if (mapInstance.markerClusterGroup) {
        mapInstance.markerClusterGroup.clearLayers();
      }

      return true;
    } catch (error) {
      console.error("Error clearing group markers:", error);
      return false;
    }
  },

  /**
   * Fits the map view to show all group markers
   * @param {string} mapId - The map instance ID
   * @param {number} padding - Padding around bounds in pixels
   * @returns {boolean} Success status
   */
  fitBoundsToMarkers: function (mapId, padding) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance || !mapInstance.markerClusterGroup) {
        return false;
      }

      // Check if there are any markers in the cluster group
      const layerCount = mapInstance.markerClusterGroup.getLayers().length;
      if (layerCount === 0) {
        return false;
      }

      const bounds = mapInstance.markerClusterGroup.getBounds();
      if (bounds.isValid()) {
        const p = padding ?? 50;
        mapInstance.map.fitBounds(bounds, {
          padding: [p, p],
          maxZoom: 15,
        });
      }

      return true;
    } catch (error) {
      console.error("Error fitting bounds to markers:", error);
      return false;
    }
  },

  /**
   * Gets the current map view state (center and zoom)
   * @param {string} mapId - The map instance ID
   * @returns {object|null} Object with {latitude, longitude, zoom}, or null if map not found
   */
  getMapState: function (mapId) {
    try {
      const mapInstance = this.maps[mapId];
      if (!mapInstance) {
        console.error("Map not found:", mapId);
        return null;
      }

      const center = mapInstance.map.getCenter();
      const zoom = mapInstance.map.getZoom();

      return {
        latitude: center.lat,
        longitude: center.lng,
        zoom: zoom,
      };
    } catch (error) {
      console.error("Error getting map state:", error);
      return null;
    }
  },
};
